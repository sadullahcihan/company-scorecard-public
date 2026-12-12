using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Application.Services.SignIn;
using CompanyScorecard.Domain.Enums;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests.Infrastructure;

/// <summary>Helpers of the spec 0017 tests: sign-in attempts, the legacy shape as raw bytes, and a hasher that counts verifications.</summary>
public static class AccountApi
{
    public static Task<HttpResponseMessage> SignInAsync(this HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { email, password }, Ct);

    /// <summary>
    /// The removed spec 0005 credential shape written as raw bytes in the test (no helper writes it since spec 0017): one
    /// HMAC-SHA512 pass of the password, keyed with a random 128-byte key stored in the salt column.
    /// </summary>
    public static PasswordCredential LegacyShapeOf(string password)
    {
        var key = RandomNumberGenerator.GetBytes(128);
        return new PasswordCredential(HMACSHA512.HashData(key, Encoding.UTF8.GetBytes(password)), key);
    }

    public const string LockText =
        "Çok fazla hatalı deneme. Bu e-posta adresiyle giriş 15 dakika kapalı; sonra yeniden dene. Şifreni hatırlamıyorsan kurum sahibine başvur.";

    public const string GenericFailureText = "E-posta veya şifre hatalı.";

    public const string ChangeLockText =
        "Çok fazla hatalı deneme. Şifre değişikliği ve bu e-posta adresiyle giriş 15 dakika kapalı. Bu oturum açık kalır; 15 dakika sonra yeniden dene.";

    public const string SessionEndedText = "Oturumunuz sona erdi. Lütfen yeniden giriş yapın.";

    /// <summary>Every authenticated read a restricted session must be refused (spec 0017 AC-4): Karne, quotes, jobs, targets, settings and more.</summary>
    public static readonly string[] AuthenticatedGets =
    [
        "/api/scorecard/karne?period=quarter", "/api/quotes", "/api/quotes/responsibles", "/api/customers", "/api/jobs", "/api/jobs/next-number",
        "/api/expenses?period=year", "/api/expenses/jobs", "/api/expense-categories", "/api/targets?year=2026", "/api/organization/settings",
        "/api/organization/users",
    ];

    /// <summary>PUT /api/me/password with the three fields.</summary>
    public static Task<HttpResponseMessage> ChangePasswordAsync(this HttpClient client, string? currentPassword, string? newPassword, string? newPasswordRepeat = null) =>
        client.PutAsJsonAsync("/api/me/password", new { currentPassword, newPassword, newPasswordRepeat = newPasswordRepeat ?? newPassword }, Ct);

    /// <summary>Swaps in the replacement token a successful change answers with (plan R3), as the SPA does.</summary>
    public static async Task UseReplacementTokenAsync(this HttpClient client, HttpResponseMessage changed)
    {
        changed.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK, await changed.Content.ReadAsStringAsync(Ct));
        var body = await changed.ReadJsonAsync();
        body.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ShouldBe(["accessToken", "expiresAt"]);
        client.DefaultRequestHeaders.Authorization = new("Bearer", body.GetProperty("accessToken").GetString());
    }

    /// <summary>A user the Owner adds through Kullanıcı ekle (spec 0012) — since spec 0017 required to change the initial password.</summary>
    public static async Task<(Guid Id, string Email)> AddThroughOwnerAsync(this ScorecardApiFactory factory, TestOrganization organization, string role, string tag)
    {
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var email = $"{tag}-{Guid.NewGuid().ToString("N")[..8]}@ilk.example";
        var response = await owner.AddUserAsync($"Elif {tag}", email, role);
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return (await response.ChangedUserIdAsync(), email);
    }

    /// <summary>Byte arrays compare by reference in a tuple: the state as one comparable string.</summary>
    public static string Fingerprint(this (byte[] Hash, byte[] Salt, int AccessVersion, bool Required) state) =>
        $"{Convert.ToHexString(state.Hash)}|{Convert.ToHexString(state.Salt)}|{state.AccessVersion}|{state.Required}";

    /// <summary>POST /api/organization/users/{id}/password-reset (spec 0019).</summary>
    public static Task<HttpResponseMessage> ResetPasswordAsync(this HttpClient client, Guid id, int version, string? temporaryPassword) =>
        client.PostAsJsonAsync($"/api/organization/users/{id}/password-reset", new { version, temporaryPassword }, Ct);

    /// <summary>Five wrong sign-ins in one minute: the address key is locked (spec 0017). The clock must already be set.</summary>
    public static async Task LockAsync(this ScorecardApiFactory factory, string email)
    {
        for (var i = 0; i < 5; i++)
        {
            await factory.CreateClient().SignInAsync(email, "yanlis-sifre-123");
        }

        (await factory.CreateClient().SignInAsync(email, factory.OwnerPassword)).StatusCode.ShouldBe(System.Net.HttpStatusCode.TooManyRequests);
    }

    /// <summary>The user's stored credential and access version.</summary>
    public static Task<(byte[] Hash, byte[] Salt, int AccessVersion, bool Required)> CredentialStateAsync(this ScorecardApiFactory factory, Guid userId) =>
        factory.QueryDatabaseAsync(async context =>
        {
            var user = await context.Users.IgnoreQueryFilters().AsNoTracking().SingleAsync(u => u.Id == userId, Ct);
            return (user.PasswordHash, user.PasswordSalt, user.AccessVersion, user.PasswordChangeRequired);
        });

    /// <summary>The failure times stored for an address key (empty when no row), read straight from <c>sign_in_throttles</c>.</summary>
    public static Task<List<DateTimeOffset>> FailuresOfAsync(this ScorecardApiFactory factory, string email)
    {
        var key = SignInKey.Of(email);
        return factory.QueryDatabaseAsync(async context =>
            (await context.SignInThrottles.AsNoTracking().SingleOrDefaultAsync(t => t.KeyHash == key, Ct))?.Failures ?? []);
    }

    /// <summary>Moves the shared fake clock to a fresh minute, a day past anything earlier tests in the class used.</summary>
    public static DateTimeOffset FreshClock(this ScorecardApiFactory factory)
    {
        var start = factory.Clock.GetUtcNow().AddDays(1);
        var fresh = new DateTimeOffset(start.Year, start.Month, start.Day, 7, 0, 0, TimeSpan.Zero);
        factory.Clock.SetUtcNow(fresh);
        return fresh;
    }

    /// <summary>Sets a user's status straight in the database (spec 0012 deactivation without the Owner dialog).</summary>
    public static Task SetStatusAsync(this ScorecardApiFactory factory, Guid userId, UserStatus status) =>
        factory.QueryDatabaseAsync(async context =>
        {
            var user = await context.Users.IgnoreQueryFilters().SingleAsync(u => u.Id == userId, Ct);
            user.Status = status;
            user.AccessVersion++;
            await context.SaveChangesAsync(Ct);
            return 0;
        });

    /// <summary>A host whose password hasher records every credential it verifies (the app's own hasher underneath).</summary>
    public static WebApplicationFactory<Program> WithCountingHasher(this ScorecardApiFactory factory, CountingHasher counter) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPasswordCredentialHasher>();
            services.AddSingleton<IPasswordCredentialHasher>(counter);
        }));
}

/// <summary>The app's hasher, recording every verified credential; thread-safe for the concurrency tests.</summary>
public sealed class CountingHasher(IPasswordCredentialHasher inner) : IPasswordCredentialHasher
{
    private readonly List<PasswordCredential> _verified = [];

    public PasswordCredential Dummy => inner.Dummy;

    public IReadOnlyList<PasswordCredential> Verified
    {
        get
        {
            lock (_verified)
            {
                return [.. _verified];
            }
        }
    }

    public void Clear()
    {
        lock (_verified)
        {
            _verified.Clear();
        }
    }

    public PasswordCredential Create(string password) => inner.Create(password);

    public PasswordCheck Verify(PasswordCredential stored, string password)
    {
        lock (_verified)
        {
            _verified.Add(stored);
        }

        return inner.Verify(stored, password);
    }
}
