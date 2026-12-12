using System.Net;
using System.Text;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Spec 0019, requirement 11 and AC-9: no response or log line carries the temporary password, a hash or salt, or a full e-mail address.</summary>
[Trait("Category", "Integration")]
public class PasswordResetCredentialSafetyTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const string Temporary = "uzun-gecici-sifre-9876";

    [Fact]
    public async Task AC9_NoSecretInResponsesOrLogs()
    {
        var organization = await factory.CreateOrganizationAsync("reset-safety");
        var mert = await factory.AddUserAsync(organization, Role.Sales, "safety");
        var logs = new CapturingLoggerProvider();
        var host = factory.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        factory.FreshClock();
        var owner = host.CreateClient();
        owner.DefaultRequestHeaders.Authorization = new("Bearer", await owner.LoginAsync(organization.OwnerEmail, factory.OwnerPassword));
        var texts = new List<string>();
        var secrets = new List<string>();
        AddText(secrets, Temporary);
        AddText(secrets, factory.OwnerPassword);
        var before = await factory.CredentialStateAsync(mert.Id);
        AddBytes(secrets, before.Hash);
        AddBytes(secrets, before.Salt);

        var version = await owner.UserVersionAsync(mert.Id);
        texts.Add(await (await owner.ResetPasswordAsync(mert.Id, version, "kisa")).Content.ReadAsStringAsync(Ct));
        texts.Add(await (await owner.ResetPasswordAsync(mert.Id, version + 4, Temporary)).Content.ReadAsStringAsync(Ct));
        texts.Add(await (await owner.ResetPasswordAsync(organization.OwnerId, 1, Temporary)).Content.ReadAsStringAsync(Ct));
        texts.Add(await (await owner.ResetPasswordAsync(Guid.NewGuid(), 1, Temporary)).Content.ReadAsStringAsync(Ct));
        var ok = await owner.ResetPasswordAsync(mert.Id, version, Temporary);
        ok.StatusCode.ShouldBe(HttpStatusCode.OK);
        texts.Add(await ok.Content.ReadAsStringAsync(Ct));
        texts.Add(await (await owner.GetAsync("/api/organization/users", Ct)).Content.ReadAsStringAsync(Ct));
        var after = await factory.CredentialStateAsync(mert.Id);
        AddBytes(secrets, after.Hash);
        AddBytes(secrets, after.Salt);
        if (after.Hash.Length == 61)
        {
            AddBytes(secrets, after.Hash[13..29]);
            AddBytes(secrets, after.Hash[29..61]);
        }

        var logLines = logs.Entries.Select(e => e.ToString()).ToList();
        logLines.ShouldNotBeEmpty();
        foreach (var secret in secrets)
        {
            foreach (var text in texts.Concat(logLines))
            {
                text.Contains(secret, StringComparison.OrdinalIgnoreCase).ShouldBeFalse($"'{secret[..Math.Min(secret.Length, 12)]}' found in a response or log line");
            }
        }

        foreach (var email in new[] { organization.OwnerEmail, mert.Email })
        {
            logLines.ShouldAllBe(line => !line.Contains(email, StringComparison.OrdinalIgnoreCase), $"no full e-mail address in a log line ({email})");
        }
    }

    private static void AddText(List<string> secrets, string password)
    {
        secrets.Add(password);
        AddBytes(secrets, Encoding.UTF8.GetBytes(password));
    }

    private static void AddBytes(List<string> secrets, byte[] bytes)
    {
        if (bytes.Length == 0)
        {
            return;
        }

        secrets.Add(Convert.ToHexString(bytes));
        secrets.Add(Convert.ToBase64String(bytes));
        secrets.Add(Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_'));
    }
}
