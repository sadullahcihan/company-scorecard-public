using System.Net;
using System.Text;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>
/// Spec 0017, requirement 17 and AC-15: no response of sign-in (success, generic 401, lock, 429), change, forced change and <c>me</c>, and no
/// log line written while handling them, holds a password, a hash or a salt in raw, hex or Base64 form, or a full e-mail address in a log line.
/// </summary>
[Trait("Category", "Integration")]
public class SignInCredentialSafetyTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const string Changed = "güvenlik testi yeni şifre";
    private const string Own = "zorunlu değişim kendi şifre";

    [Fact]
    public async Task AC15_NoSecretInAnyResponseOrLog()
    {
        var organization = await factory.CreateOrganizationAsync("safety");
        var elif = await factory.AddThroughOwnerAsync(organization, "Sales", "safety");
        var logs = new CapturingLoggerProvider();
        var host = factory.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        factory.FreshClock();
        var texts = new List<string>();
        var secrets = new List<string>();
        foreach (var password in new[] { factory.OwnerPassword, Changed, Own, UserAdminApi.NewUserPassword, "yanlis-sifre-123" })
        {
            AddText(secrets, password);
        }

        var ownerId = await factory.UserIdAsync(organization.OwnerEmail);
        AddCredential(secrets, await factory.CredentialStateAsync(ownerId));
        AddCredential(secrets, await factory.CredentialStateAsync(elif.Id));

        // sign-in: success, generic 401, lock; me
        var owner = host.CreateClient();
        var signIn = await owner.SignInAsync(organization.OwnerEmail, factory.OwnerPassword);
        texts.Add(await signIn.Content.ReadAsStringAsync(Ct));
        owner.DefaultRequestHeaders.Authorization = new("Bearer", (await signIn.ReadJsonAsync()).GetProperty("accessToken").GetString());
        texts.Add(await (await owner.GetAsync("/api/me", Ct)).Content.ReadAsStringAsync(Ct));
        for (var i = 0; i < 6; i++)
        {
            texts.Add(await (await host.CreateClient().SignInAsync(organization.SalesEmail, "yanlis-sifre-123")).Content.ReadAsStringAsync(Ct));
        }

        // 429: one address over the limit
        var flooding = host.CreateClient();
        flooding.DefaultRequestHeaders.Add(ClientAddressStartupFilter.HeaderName, "203.0.113.99");
        HttpResponseMessage last = null!;
        for (var i = 0; i < 21; i++)
        {
            last = await flooding.SignInAsync($"tara-{i}@boreas.example", "yanlis-sifre-123");
        }

        last.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        texts.Add(await last.Content.ReadAsStringAsync(Ct));

        // change: refused, wrong, success
        texts.Add(await (await owner.ChangePasswordAsync(factory.OwnerPassword, "kisa")).Content.ReadAsStringAsync(Ct));
        texts.Add(await (await owner.ChangePasswordAsync("yanlis-sifre-123", Changed)).Content.ReadAsStringAsync(Ct));
        var changed = await owner.ChangePasswordAsync(factory.OwnerPassword, Changed);
        texts.Add(await changed.Content.ReadAsStringAsync(Ct));
        await owner.UseReplacementTokenAsync(changed);
        texts.Add(await (await owner.GetAsync("/api/me", Ct)).Content.ReadAsStringAsync(Ct));
        AddCredential(secrets, await factory.CredentialStateAsync(ownerId));

        // forced change: restricted me, 403, wrong initial, success
        var restricted = host.CreateClient();
        var restrictedSignIn = await restricted.SignInAsync(elif.Email, UserAdminApi.NewUserPassword);
        texts.Add(await restrictedSignIn.Content.ReadAsStringAsync(Ct));
        restricted.DefaultRequestHeaders.Authorization = new("Bearer", (await restrictedSignIn.ReadJsonAsync()).GetProperty("accessToken").GetString());
        texts.Add(await (await restricted.GetAsync("/api/me", Ct)).Content.ReadAsStringAsync(Ct));
        texts.Add(await (await restricted.GetAsync("/api/quotes", Ct)).Content.ReadAsStringAsync(Ct));
        texts.Add(await (await restricted.ChangePasswordAsync("yanlis-sifre-123", Own)).Content.ReadAsStringAsync(Ct));
        var forced = await restricted.ChangePasswordAsync(UserAdminApi.NewUserPassword, Own);
        texts.Add(await forced.Content.ReadAsStringAsync(Ct));
        forced.StatusCode.ShouldBe(HttpStatusCode.OK);
        AddCredential(secrets, await factory.CredentialStateAsync(elif.Id));

        var logLines = logs.Entries.Select(e => e.ToString()).ToList();
        foreach (var secret in secrets.Where(s => s.Length > 0))
        {
            foreach (var text in texts.Concat(logLines))
            {
                text.Contains(secret, StringComparison.OrdinalIgnoreCase).ShouldBeFalse($"'{Shorten(secret)}' found in: {Shorten(text)}");
            }
        }

        foreach (var email in new[] { organization.OwnerEmail, organization.SalesEmail, elif.Email, "tara-0@boreas.example" })
        {
            logLines.ShouldAllBe(line => !line.Contains(email, StringComparison.OrdinalIgnoreCase), $"no full e-mail address in a log line ({email})");
        }
    }

    private static void AddCredential(List<string> secrets, (byte[] Hash, byte[] Salt, int AccessVersion, bool Required) credential)
    {
        foreach (var bytes in new[] { credential.Hash, credential.Salt }.Where(b => b.Length > 0))
        {
            AddBytes(secrets, bytes);
        }

        if (credential.Hash.Length == 61)
        {
            AddBytes(secrets, credential.Hash[13..29]);
            AddBytes(secrets, credential.Hash[29..61]);
        }
    }

    private static void AddText(List<string> secrets, string password)
    {
        secrets.Add(password);
        AddBytes(secrets, Encoding.UTF8.GetBytes(password));
    }

    private static void AddBytes(List<string> secrets, byte[] bytes)
    {
        secrets.Add(Convert.ToHexString(bytes));
        secrets.Add(Convert.ToBase64String(bytes));
        secrets.Add(Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_'));
    }

    private static string Shorten(string text) => text.Length <= 60 ? text : text[..60] + "…";
}
