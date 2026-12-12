using System.Net;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Spec 0012 AC-4 (parallel additions), AC-7 (the last active Owner under concurrency) and AC-9 (stale versions).</summary>
[Trait("Category", "Integration")]
public class UserAdminConcurrencyTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const int ParallelRuns = 25;

    [Fact]
    public async Task AC4_ParallelAddsSameEmail_OneUserOneRefusal_No500()
    {
        var organization = await factory.CreateOrganizationAsync("parallel-add");
        var first = await factory.SignedInAsync(organization.OwnerEmail);
        var second = await factory.SignedInAsync(organization.OwnerEmail);

        for (var run = 0; run < 5; run++)
        {
            var email = $"Paralel{run}-{Guid.NewGuid():N}@yeni.example";
            var results = await Task.WhenAll(
                first.AddUserAsync("Birinci", email, "Viewer"),
                second.AddUserAsync("İkinci", email.ToLowerInvariant(), "Sales"));

            results.Select(r => (int)r.StatusCode).Order().ToList().ShouldBe([201, 400]);
            var refused = results.Single(r => r.StatusCode == HttpStatusCode.BadRequest);
            (await refused.FieldErrorsAsync())["Email"].ShouldBe(["Bu e-posta adresi zaten kullanılıyor."]);
        }

        (await factory.UserCountAsync(organization)).ShouldBe(4 + 5);
        (await factory.UserEventsOfAsync(organization)).Count.ShouldBe(5); // the refused additions left no event behind
    }

    [Fact]
    public async Task AC7_OnlyOwner_SelfDemoteOrDeactivate_400()
    {
        var organization = await factory.CreateOrganizationAsync("only-owner");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var version = await owner.UserVersionAsync(organization.OwnerId);

        var demote = await owner.ChangeRoleAsync(organization.OwnerId, "Finance", version);
        var deactivate = await owner.DeactivateAsync(organization.OwnerId, version);

        await demote.ShouldBePlainProblemAsync(HttpStatusCode.BadRequest, "Kurumda en az bir etkin kurum sahibi kalmalı.");
        await deactivate.ShouldBePlainProblemAsync(HttpStatusCode.BadRequest, "Kurumda en az bir etkin kurum sahibi kalmalı.");
        var row = await factory.UserRowAsync(organization.OwnerId);
        (row.Role, row.Status, row.AccessVersion).ShouldBe((Role.Owner, UserStatus.Active, version));
        (await factory.UserEventsAsync(organization.OwnerId)).ShouldBeEmpty();
        (await owner.GetAsync("/api/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AC7_DeactivatedOwner_DoesNotCountAsAnActiveOwner()
    {
        var organization = await factory.CreateOrganizationAsync("deactivated-owner");
        var secondEmail = await factory.AddNamedUserAsync(organization, Role.Owner, "İkinci Sahip");
        var secondId = await factory.UserIdAsync(secondEmail);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        (await owner.DeactivateAsync(secondId, await owner.UserVersionAsync(secondId))).StatusCode.ShouldBe(HttpStatusCode.OK);

        var list = await owner.ListUsersAsync();
        list.GetProperty("ownerCount").GetInt32().ShouldBe(1);
        list.GetProperty("deactivatedCount").GetInt32().ShouldBe(1);
        (await owner.DeactivateAsync(organization.OwnerId, list.VersionOf(organization.OwnerId))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AC7_TwoOwners_SelfDemote_Succeeds_Old401()
    {
        var organization = await factory.CreateOrganizationAsync("two-owners");
        var secondEmail = await factory.AddNamedUserAsync(organization, Role.Owner, "İkinci Sahip");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var response = await owner.ChangeRoleAsync(organization.OwnerId, "Finance", await owner.UserVersionAsync(organization.OwnerId));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        await (await owner.GetAsync("/api/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        var second = await factory.SignedInAsync(secondEmail);
        (await second.ListUsersAsync()).GetProperty("ownerCount").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task AC7_ParallelSelfDemotions_LeaveExactlyOneActiveOwner()
    {
        for (var run = 0; run < ParallelRuns; run++)
        {
            var organization = await factory.CreateOrganizationAsync($"parallel-owners-{run}");
            var secondEmail = await factory.AddNamedUserAsync(organization, Role.Owner, "İkinci Sahip");
            var secondId = await factory.UserIdAsync(secondEmail);
            var first = await factory.SignedInAsync(organization.OwnerEmail);
            var second = await factory.SignedInAsync(secondEmail);
            var firstVersion = await first.UserVersionAsync(organization.OwnerId);
            var secondVersion = await first.UserVersionAsync(secondId);

            // Each demotes or deactivates themselves, at the same moment.
            var demoteOrDeactivate = run % 2 == 0;
            var results = await Task.WhenAll(
                demoteOrDeactivate ? first.ChangeRoleAsync(organization.OwnerId, "Viewer", firstVersion) : first.DeactivateAsync(organization.OwnerId, firstVersion),
                demoteOrDeactivate ? second.ChangeRoleAsync(secondId, "Viewer", secondVersion) : second.DeactivateAsync(secondId, secondVersion));

            results.Select(r => (int)r.StatusCode).Order().ToList().ShouldBe([200, 400], $"run {run}");
            var owners = await factory.QueryDatabaseAsync(context =>
                context.Users.IgnoreQueryFilters().CountAsync(u => u.OrganizationId == organization.Id && u.Role == Role.Owner && u.Status == UserStatus.Active, Ct));
            owners.ShouldBe(1, $"run {run}");
        }
    }

    [Theory]
    [InlineData(false, "role", "role")]
    [InlineData(false, "role", "deactivate")]
    [InlineData(false, "role", "reactivate")]
    [InlineData(false, "deactivate", "role")]
    [InlineData(false, "deactivate", "deactivate")]
    [InlineData(false, "deactivate", "reactivate")]
    [InlineData(true, "reactivate", "role")]
    [InlineData(true, "reactivate", "deactivate")]
    [InlineData(true, "reactivate", "reactivate")]
    public async Task AC9_SameLoadedState_SecondGets409_NoWriteNoEvent(bool startDeactivated, string firstChange, string secondChange)
    {
        var organization = await factory.CreateOrganizationAsync("stale");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var otherOwner = await factory.SignedInAsync(organization.OwnerEmail);
        var id = await factory.UserIdAsync(organization.FinanceEmail);
        if (startDeactivated)
        {
            (await owner.DeactivateAsync(id, await owner.UserVersionAsync(id))).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var loaded = await owner.UserVersionAsync(id);
        var events = (await factory.UserEventsAsync(id)).Count;

        (await Send(owner, firstChange, id, loaded)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var afterFirst = await factory.UserRowAsync(id);
        var second = await Send(otherOwner, secondChange, id, loaded);

        await second.ShouldBePlainProblemAsync(HttpStatusCode.Conflict, "Kullanıcı bu arada değişti.");
        var row = await factory.UserRowAsync(id);
        (row.Role, row.Status, row.AccessVersion).ShouldBe((afterFirst.Role, afterFirst.Status, afterFirst.AccessVersion));
        (await factory.UserEventsAsync(id)).Count.ShouldBe(events + 1);
    }

    [Fact]
    public async Task AC9_AfterReload_Succeeds()
    {
        var organization = await factory.CreateOrganizationAsync("stale-reload");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var other = await factory.SignedInAsync(organization.OwnerEmail);
        var id = await factory.UserIdAsync(organization.SalesEmail);
        var loaded = await owner.UserVersionAsync(id);
        (await other.ChangeRoleAsync(id, "Finance", loaded)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await owner.ChangeRoleAsync(id, "Viewer", loaded)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var reloaded = await owner.UserVersionAsync(id);
        var response = await owner.ChangeRoleAsync(id, "Viewer", reloaded);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await factory.UserRowAsync(id)).Role.ShouldBe(Role.Viewer);
    }

    private static Task<HttpResponseMessage> Send(HttpClient client, string change, Guid id, int version) => change switch
    {
        "role" => client.ChangeRoleAsync(id, "Viewer", version),
        "deactivate" => client.DeactivateAsync(id, version),
        "reactivate" => client.ReactivateAsync(id, version),
        _ => throw new ArgumentOutOfRangeException(nameof(change)),
    };
}
