using System.Net;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Spec 0019, requirement 4 and AC-3: a successful reset lifts the sign-in lock of the user's address; nothing else does.</summary>
[Trait("Category", "Integration")]
public class PasswordResetLockTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const string Temporary = "gecici-sifre-12";

    [Fact]
    public async Task AC3_WorkedExample_FakeClock_LockLifted()
    {
        var organization = await factory.CreateOrganizationAsync("reset-lock");
        var mert = await factory.AddUserAsync(organization, Role.Sales, "mert");
        var ten = factory.FreshClock();
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        for (var minute = 0; minute < 4; minute++)
        {
            factory.Clock.SetUtcNow(ten.AddMinutes(minute));
            await (await factory.CreateClient().SignInAsync(mert.Email, "yanlis-sifre-123")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        }

        factory.Clock.SetUtcNow(ten.AddMinutes(5));
        (await factory.CreateClient().SignInAsync(mert.Email, "yanlis-sifre-123")).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);

        factory.Clock.SetUtcNow(ten.AddMinutes(7));
        (await owner.ResetPasswordAsync(mert.Id, await owner.UserVersionAsync(mert.Id), Temporary)).StatusCode.ShouldBe(HttpStatusCode.OK);

        factory.Clock.SetUtcNow(ten.AddMinutes(8));
        (await factory.CreateClient().SignInAsync(mert.Email, Temporary)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AC3_CountStartsAtZero()
    {
        var organization = await factory.CreateOrganizationAsync("reset-count");
        var mert = await factory.AddUserAsync(organization, Role.Sales, "count");
        factory.FreshClock();
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        for (var i = 0; i < 3; i++)
        {
            await factory.CreateClient().SignInAsync(mert.Email, "yanlis-sifre-123");
        }

        (await factory.FailuresOfAsync(mert.Email)).Count.ShouldBe(3);

        (await owner.ResetPasswordAsync(mert.Id, await owner.UserVersionAsync(mert.Id), Temporary)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await factory.FailuresOfAsync(mert.Email)).ShouldBeEmpty();
        for (var i = 0; i < 4; i++)
        {
            await (await factory.CreateClient().SignInAsync(mert.Email, "yanlis-sifre-123")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        }
    }

    [Fact]
    public async Task AC3_RefusedOrConflicting_LockStays()
    {
        var organization = await factory.CreateOrganizationAsync("reset-lockstays");
        var mert = await factory.AddUserAsync(organization, Role.Sales, "stays");
        factory.FreshClock();
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var sales = await factory.SignedInAsync(organization.SalesEmail);
        await factory.LockAsync(mert.Email);
        var version = await owner.UserVersionAsync(mert.Id);

        (await owner.ResetPasswordAsync(mert.Id, version, "kisa")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await owner.ResetPasswordAsync(mert.Id, version + 3, Temporary)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await sales.ResetPasswordAsync(mert.Id, version, Temporary)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await owner.ResetPasswordAsync(Guid.NewGuid(), 1, Temporary)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await factory.CreateClient().SignInAsync(mert.Email, factory.OwnerPassword)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task AC3_OtherAddressLockUntouched()
    {
        var organization = await factory.CreateOrganizationAsync("reset-otherlock");
        var mert = await factory.AddUserAsync(organization, Role.Sales, "one");
        var other = await factory.AddUserAsync(organization, Role.Sales, "two");
        factory.FreshClock();
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        await factory.LockAsync(other.Email);

        (await owner.ResetPasswordAsync(mert.Id, await owner.UserVersionAsync(mert.Id), Temporary)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await factory.CreateClient().SignInAsync(other.Email, factory.OwnerPassword)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }
}
