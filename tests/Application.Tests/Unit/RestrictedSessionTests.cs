using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Auth.Commands.ChangeOwnPassword;
using CompanyScorecard.Application.Features.Auth.Commands.Login;
using CompanyScorecard.Application.Features.Auth.Queries.GetMe;
using CompanyScorecard.Application.Features.Customers.Commands.Create;
using CompanyScorecard.Application.Features.Customers.Dtos;
using CompanyScorecard.Application.Pipelines;
using CompanyScorecard.Application.Tests.TestDoubles;
using CompanyScorecard.Domain.Enums;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>Spec 0017, requirement 6 and plan R4: a restricted session runs only the allow-listed requests.</summary>
[Trait("Category", "Unit")]
public class RestrictedSessionTests
{
    private static readonly Guid _organizationId = Guid.NewGuid();

    [Fact]
    public async Task AC4_Restricted_OtherRequest_403PasswordChangeRequired_HandlerNotRun()
    {
        var behavior = new AuthorizationBehavior<CreateCustomerCommand, CustomerResponse>(new TestCurrentUser(_organizationId, Role.Owner), SessionValidatorStub.Restricted);

        var exception = await Should.ThrowAsync<PasswordChangeRequiredException>(() => behavior.Handle(
            new CreateCustomerCommand("Yeni Müşteri", null),
            _ => throw new InvalidOperationException("handler must not run"),
            TestContext.Current.CancellationToken));

        exception.Message.ShouldBe(SecurityMessages.PasswordChangeRequired);
    }

    [Fact]
    public async Task AC4_Restricted_GetMeAndChangeOwnPassword_Run()
    {
        var me = new AuthorizationBehavior<GetMeQuery, MeResponse>(new TestCurrentUser(_organizationId, Role.Viewer), SessionValidatorStub.Restricted);
        var change = new AuthorizationBehavior<ChangeOwnPasswordCommand, LoggedInResponse>(new TestCurrentUser(_organizationId, Role.Viewer), SessionValidatorStub.Restricted);
        var meRan = false;
        var changeRan = false;

        await me.Handle(new GetMeQuery(), _ => { meRan = true; return Task.FromResult<MeResponse>(null!); }, TestContext.Current.CancellationToken);
        await change.Handle(new ChangeOwnPasswordCommand("a", "b", "b"), _ => { changeRan = true; return Task.FromResult<LoggedInResponse>(null!); }, TestContext.Current.CancellationToken);

        meRan.ShouldBeTrue();
        changeRan.ShouldBeTrue();
    }

    [Fact]
    public async Task AC5_EndedBeatsRestricted_401()
    {
        var behavior = new AuthorizationBehavior<GetMeQuery, MeResponse>(new TestCurrentUser(_organizationId, Role.Owner), SessionValidatorStub.Ended);

        await Should.ThrowAsync<AuthenticationFailedException>(() => behavior.Handle(
            new GetMeQuery(), _ => throw new InvalidOperationException("handler must not run"), TestContext.Current.CancellationToken));
    }
}
