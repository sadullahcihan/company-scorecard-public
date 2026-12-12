using System.Net;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Spec 0012 AC-13 (and plan R11): the initial password, its hash and salt (raw, hex, Base64) and a full e-mail address never appear in a response, a ProblemDetails or a log line.</summary>
[Trait("Category", "Integration")]
public class UserCredentialSafetyTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC13_NoPasswordHashSaltOrEmail_InResponsesProblemsLogs()
    {
        var organization = await factory.CreateOrganizationAsync("safety");
        var logs = new CapturingLoggerProvider();
        var logged = factory.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        var owner = logged.CreateClient();
        owner.DefaultRequestHeaders.Authorization = new("Bearer", await owner.LoginAsync(organization.OwnerEmail, factory.OwnerPassword));
        var password = $"gizli-{Guid.NewGuid():N}";
        var email = $"gizli.{Guid.NewGuid():N}@yeni.example";
        var before = logs.Entries.Count;
        var bodies = new List<string>();

        async Task<HttpResponseMessage> Capture(Task<HttpResponseMessage> call)
        {
            var response = await call;
            bodies.Add(await response.Content.ReadAsStringAsync(Ct));
            return response;
        }

        var added = await Capture(owner.AddUserAsync("Gizli Kişi", email, "Sales", password));
        added.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = await factory.UserIdAsync(email);
        var version = await owner.UserVersionAsync(id);
        (await Capture(owner.AddUserAsync("Gizli Kişi", email, "Sales", password))).StatusCode.ShouldBe(HttpStatusCode.BadRequest); // taken: ProblemDetails
        (await Capture(owner.AddUserAsync("Gizli Kişi", "bozuk", "Sales", password))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Capture(owner.ChangeRoleAsync(id, "Viewer", version + 7))).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await Capture(owner.ChangeRoleAsync(id, "Viewer", version))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Capture(owner.DeactivateAsync(id, version + 1))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Capture(owner.ReactivateAsync(id, version + 2))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Capture(owner.GetAsync("/api/organization/users", Ct))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Capture(owner.GetAsync("/api/me", Ct))).StatusCode.ShouldBe(HttpStatusCode.OK);

        var user = await factory.UserRowAsync(id);
        var secrets = new[]
        {
            password,
            Convert.ToHexString(user.PasswordHash),
            Convert.ToBase64String(user.PasswordHash),
            Convert.ToHexString(user.PasswordSalt),
            Convert.ToBase64String(user.PasswordSalt),
        }.Where(s => s.Length > 0).ToList();
        var text = string.Join('\n', bodies);
        var entries = string.Join('\n', logs.Entries.Skip(before).Select(e => e.ToString()));
        entries.ShouldNotBeEmpty();
        foreach (var secret in secrets)
        {
            text.ShouldNotContain(secret, Case.Insensitive);
            entries.ShouldNotContain(secret, Case.Insensitive);
        }

        // The list shows e-mail addresses (that is its purpose); a log line never carries a full one.
        entries.ShouldNotContain(email, Case.Insensitive);
        entries.ShouldNotContain(organization.OwnerEmail, Case.Insensitive);
        (await owner.GetAsync("/api/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AC13_ParallelDuplicateAdd_UniqueViolationLog_CarriesNoKey()
    {
        var organization = await factory.CreateOrganizationAsync("safety-parallel");
        var logs = new CapturingLoggerProvider();
        var logged = factory.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        var first = logged.CreateClient();
        first.DefaultRequestHeaders.Authorization = new("Bearer", await first.LoginAsync(organization.OwnerEmail, factory.OwnerPassword));
        var second = logged.CreateClient();
        second.DefaultRequestHeaders.Authorization = first.DefaultRequestHeaders.Authorization;

        for (var run = 0; run < 5; run++)
        {
            var email = $"Cift{run}.{Guid.NewGuid():N}@yeni.example";
            var results = await Task.WhenAll(first.AddUserAsync("Bir", email, "Viewer"), second.AddUserAsync("İki", email, "Viewer"));
            results.Select(r => (int)r.StatusCode).Order().ToList().ShouldBe([201, 400], $"run {run}");
            logs.Entries.Select(e => e.ToString()).ShouldNotContain(line => line.Contains(email, StringComparison.OrdinalIgnoreCase), $"run {run}");
        }
    }
}
