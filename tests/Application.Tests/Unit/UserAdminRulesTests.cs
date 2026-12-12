using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Features.Users.Constants;
using CompanyScorecard.Application.Features.Users.Rules;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Application.Tests.TestDoubles;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using NArchitecture.Core.CrossCuttingConcerns.Exception.Types;
using NSubstitute;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-5, AC-7, AC-9 — the rules of a user change and their order: lock → actor → staleness → not found → (handler: deactivated role, no-op) → last Owner.</summary>
[Trait("Category", "Unit")]
public class UserAdminRulesTests
{
    private static readonly Guid _organizationId = Guid.NewGuid();
    private readonly Guid _actorId = Guid.NewGuid();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IUserAdminLock _lock = Substitute.For<IUserAdminLock>();
    private readonly List<string> _calls = [];

    private UserAdminRules Rules(int tokenVersion = 4)
    {
        _lock.AcquireAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(_ => { _calls.Add("lock"); return Task.CompletedTask; });
        _users.GetSessionStateAsync(_actorId, Arg.Any<CancellationToken>()).Returns(_ => { _calls.Add("actor"); return new UserSessionState(UserStatus.Active, 4); });
        return new UserAdminRules(new TestCurrentUser(_organizationId, Role.Owner, _actorId, tokenVersion), _users, _lock);
    }

    private User Target(int version = 2)
    {
        var user = new User { Id = Guid.NewGuid(), Role = Role.Sales, AccessVersion = version };
        _users.GetForUpdateAsync(user.Id, Arg.Any<CancellationToken>()).Returns(_ => { _calls.Add("target"); return user; });
        return user;
    }

    [Fact]
    public async Task AC7_LockComesFirst_ThenTheActor_ThenTheTarget()
    {
        var target = Target();

        var loaded = await Rules().LoadTargetAsync(target.Id, 2, TestContext.Current.CancellationToken);

        loaded.ShouldBe(target);
        _calls.ShouldBe(["lock", "actor", "target"]);
        await _lock.Received(1).AcquireAsync(_organizationId, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(UserStatus.Deactivated, 4)]
    [InlineData(UserStatus.Active, 5)]
    public async Task AC7_ActorChangedMeanwhile_IsSessionEnded_AndTheTargetIsNotRead(UserStatus status, int version)
    {
        var rules = Rules();
        _users.GetSessionStateAsync(_actorId, Arg.Any<CancellationToken>()).Returns(new UserSessionState(status, version));
        var target = Target();

        await Should.ThrowAsync<AuthenticationFailedException>(() => rules.LoadTargetAsync(target.Id, 2, TestContext.Current.CancellationToken));
        await _users.DidNotReceiveWithAnyArgs().GetForUpdateAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AC9_StaleVersion_Is409()
    {
        var target = Target(version: 3);

        var exception = await Should.ThrowAsync<ConcurrencyConflictException>(() => Rules().LoadTargetAsync(target.Id, 2, TestContext.Current.CancellationToken));

        exception.Message.ShouldBe(UsersMessages.ConcurrencyConflict);
    }

    [Fact]
    public async Task AC11_UserNotInTheOrganization_Is404()
    {
        _users.GetForUpdateAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((User?)null);

        await Should.ThrowAsync<NotFoundException>(() => Rules().LoadTargetAsync(Guid.NewGuid(), 1, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void AC5_DeactivatedUsersRole_IsRefused_ActiveIsNot()
    {
        var rules = Rules();

        rules.DeactivatedUserRoleShouldNotChange(new User { Status = UserStatus.Active });
        Should.Throw<BusinessException>(() => rules.DeactivatedUserRoleShouldNotChange(new User { Status = UserStatus.Deactivated }))
            .Message.ShouldBe(UsersMessages.DeactivatedRole);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, true)]
    [InlineData(2, false)]
    public async Task AC7_LastActiveOwner_IsRefusedOnlyWhenOneRemains(int activeOwners, bool refused)
    {
        _users.CountActiveOwnersAsync(Arg.Any<CancellationToken>()).Returns(activeOwners);
        var rules = Rules();

        if (refused)
        {
            (await Should.ThrowAsync<BusinessException>(() => rules.AnActiveOwnerShouldRemainAsync(TestContext.Current.CancellationToken)))
                .Message.ShouldBe(UsersMessages.LastOwner);
        }
        else
        {
            await rules.AnActiveOwnerShouldRemainAsync(TestContext.Current.CancellationToken);
        }
    }
}
