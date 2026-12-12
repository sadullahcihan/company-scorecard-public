using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Application.Tests.TestDoubles;
using CompanyScorecard.Domain.Enums;
using NSubstitute;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-8 — the session check: the user exists in the token's organization, is active, and carries the token's access version.</summary>
[Trait("Category", "Unit")]
public class SessionValidatorTests
{
    private static readonly Guid _organizationId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();

    [Fact]
    public async Task AC8_ActiveUser_SameVersion_IsCurrent() =>
        (await Validator(tokenVersion: 3, new UserSessionState(UserStatus.Active, 3)).IsSessionCurrentAsync(TestContext.Current.CancellationToken)).ShouldBeTrue();

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public async Task AC8_OtherVersion_IsEnded(int rowVersion) =>
        (await Validator(tokenVersion: 3, new UserSessionState(UserStatus.Active, rowVersion)).IsSessionCurrentAsync(TestContext.Current.CancellationToken)).ShouldBeFalse();

    [Fact]
    public async Task AC8_DeactivatedUser_IsEnded_EvenAtTheSameVersion() =>
        (await Validator(tokenVersion: 3, new UserSessionState(UserStatus.Deactivated, 3)).IsSessionCurrentAsync(TestContext.Current.CancellationToken)).ShouldBeFalse();

    [Fact]
    public async Task AC8_UserNotFoundInTheTokensOrganization_IsEnded() =>
        (await Validator(tokenVersion: 3, state: null).IsSessionCurrentAsync(TestContext.Current.CancellationToken)).ShouldBeFalse();

    [Fact]
    public async Task AC8_NoUser_IsEnded_WithoutReadingTheDatabase()
    {
        var validator = new SessionValidator(TestCurrentUser.Anonymous, _users);

        (await validator.IsSessionCurrentAsync(TestContext.Current.CancellationToken)).ShouldBeFalse();
        await _users.DidNotReceiveWithAnyArgs().GetSessionStateAsync(default, TestContext.Current.CancellationToken);
    }

    private SessionValidator Validator(int tokenVersion, UserSessionState? state)
    {
        _users.GetSessionStateAsync(_userId, Arg.Any<CancellationToken>()).Returns(state);
        return new SessionValidator(new TestCurrentUser(_organizationId, Role.Owner, _userId, tokenVersion), _users);
    }
}
