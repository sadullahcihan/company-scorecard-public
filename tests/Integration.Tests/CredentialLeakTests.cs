using System.Net.Http.Json;
using System.Text;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Spec 0013, CB-6: no response and no log line of sign-in holds a password or a credential in any encoding.</summary>
[Trait("Category", "Integration")]
public class CredentialLeakTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const string Password = "Sizinti-sifresi-2026";

    [Fact]
    public async Task CB6_ResponsesAndLogs_OfSuccessFailureUpgradeAndFailedUpgrade_HoldNoCredentialData()
    {
        var organization = await factory.CreateOrganizationAsync("leak");
        var logs = new CapturingLoggerProvider();
        var host = factory.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        var texts = new List<string>();
        var secrets = new List<string>();
        AddTextEncodings(secrets, Password);
        AddTextEncodings(secrets, Password + "x");
        AddTextEncodings(secrets, factory.OwnerPassword);

        // 1. success with a current credential (+ the user data endpoint)
        var current = await UpgradeFixture.CredentialOfAsync(factory, organization.OwnerId);
        AddEncodings(secrets, current);
        var ownerClient = host.CreateClient();
        var ownerLogin = await ownerClient.PostAsJsonAsync("/api/auth/login", new { email = organization.OwnerEmail, password = factory.OwnerPassword }, Ct);
        texts.Add(await ownerLogin.Content.ReadAsStringAsync(Ct));
        ownerClient.DefaultRequestHeaders.Authorization = new("Bearer", (await ownerLogin.ReadJsonAsync()).GetProperty("accessToken").GetString());
        texts.Add(await (await ownerClient.GetAsync("/api/me", Ct)).Content.ReadAsStringAsync(Ct));
        var usersResponse = await ownerClient.GetAsync("/api/organization/users", Ct);
        usersResponse.IsSuccessStatusCode.ShouldBeTrue();
        texts.Add(await usersResponse.Content.ReadAsStringAsync(Ct));

        // 2. failure: wrong password for a lower-cost user (spec 0017 removed the legacy user of this case; the lower-cost upgrade stays)
        var lowerCost = TestCredentials.V3At(Password, 100_000);
        AddEncodings(secrets, lowerCost);
        var lowerCostUser = await UpgradeFixture.AddUserAsync(factory, organization, Role.Sales, lowerCost);
        var failure = await host.CreateClient().PostAsJsonAsync("/api/auth/login", new { email = lowerCostUser.Email, password = Password + "x" }, Ct);
        texts.Add(await failure.Content.ReadAsStringAsync(Ct));

        // 3. upgrade: the right password for the lower-cost user
        var upgrade = await host.CreateClient().PostAsJsonAsync("/api/auth/login", new { email = lowerCostUser.Email, password = Password }, Ct);
        texts.Add(await upgrade.Content.ReadAsStringAsync(Ct));
        AddEncodings(secrets, await UpgradeFixture.CredentialOfAsync(factory, lowerCostUser.Id));

        // 4. failed upgrade: another lower-cost user whose row cannot be updated
        var refused = TestCredentials.V3At(Password, 100_000);
        AddEncodings(secrets, refused);
        var refusedUser = await UpgradeFixture.AddUserAsync(factory, organization, Role.Finance, refused);
        await using (await UpgradeFixture.RefuseCredentialUpdatesAsync(factory, refusedUser.Id))
        {
            var failedUpgrade = await host.CreateClient().PostAsJsonAsync("/api/auth/login", new { email = refusedUser.Email, password = Password }, Ct);
            failedUpgrade.IsSuccessStatusCode.ShouldBeTrue();
            texts.Add(await failedUpgrade.Content.ReadAsStringAsync(Ct));
        }

        var listAfter = await ownerClient.GetAsync("/api/organization/users", Ct);
        listAfter.IsSuccessStatusCode.ShouldBeTrue();
        texts.Add(await listAfter.Content.ReadAsStringAsync(Ct));

        logs.Entries.ShouldContain(e => e.Level == LogLevel.Warning && e.Message.Contains("upgrade failed", StringComparison.Ordinal), "the failed upgrade is logged");
        logs.Entries.Where(e => e.Message.Contains("upgrade failed", StringComparison.Ordinal))
            .ShouldAllBe(e => e.Exception == null, "the warning names the exception type only, never the exception object");
        texts.AddRange(logs.Entries.Select(e => e.ToString()));

        foreach (var secret in secrets.Where(s => s.Length > 0))
        {
            foreach (var text in texts)
            {
                text.Contains(secret, StringComparison.OrdinalIgnoreCase).ShouldBeFalse($"'{Shorten(secret)}' found in: {Shorten(text)}");
            }
        }
    }

    private static void AddEncodings(List<string> secrets, PasswordCredential credential)
    {
        foreach (var bytes in new[] { credential.Hash, credential.Salt }.Where(b => b.Length > 0))
        {
            AddByteEncodings(secrets, bytes);
        }

        // The V3 format (version 1 byte, PRF 4, iterations 4, salt length 4, salt 16, key 32) embeds the salt and the
        // key; a leak of either part alone is a leak, so each is searched on its own.
        if (credential.Hash.Length == 61 && credential.Hash[0] == 0x01)
        {
            AddByteEncodings(secrets, credential.Hash[13..29]);
            AddByteEncodings(secrets, credential.Hash[29..61]);
        }
    }

    private static void AddByteEncodings(List<string> secrets, byte[] bytes)
    {
        secrets.Add(Convert.ToHexString(bytes));
        secrets.Add(Convert.ToBase64String(bytes));
        secrets.Add(Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_'));
    }

    private static void AddTextEncodings(List<string> secrets, string password)
    {
        secrets.Add(password);
        AddByteEncodings(secrets, Encoding.UTF8.GetBytes(password));
    }

    private static string Shorten(string text) => text.Length <= 60 ? text : text[..60] + "…";
}
