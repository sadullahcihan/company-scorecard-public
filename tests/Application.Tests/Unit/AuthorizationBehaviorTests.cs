using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Customers.Commands.Create;
using CompanyScorecard.Application.Features.Customers.Dtos;
using CompanyScorecard.Application.Pipelines;
using CompanyScorecard.Application.Tests.TestDoubles;
using CompanyScorecard.Domain.Enums;
using NArchitecture.Core.CrossCuttingConcerns.Exception.Types;
using NArchitecture.Core.Mediator;
using Shouldly;
using ISecuredRequest = NArchitecture.Core.Application.Pipelines.Authorization.ISecuredRequest;

namespace CompanyScorecard.Application.Tests.Unit;

[Trait("Category", "Unit")]
public class AuthorizationBehaviorTests
{
    private static readonly Guid _organizationId = Guid.NewGuid();

    [Fact]
    public async Task AC5_RequestWithoutRoleDeclaration_IsRefused()
    {
        var handlerCalled = false;
        var behavior = new AuthorizationBehavior<UndeclaredRequest, string>(new TestCurrentUser(_organizationId, Role.Owner), SessionValidatorStub.Valid);

        await Should.ThrowAsync<AuthorizationException>(() => behavior.Handle(
            new UndeclaredRequest(),
            _ => { handlerCalled = true; return Task.FromResult("ran"); },
            TestContext.Current.CancellationToken));

        handlerCalled.ShouldBeFalse();
    }

    [Fact]
    public async Task AC5_RequestWithEmptyRoleList_IsRefused()
    {
        var behavior = new AuthorizationBehavior<EmptyRolesRequest, string>(new TestCurrentUser(_organizationId, Role.Owner), SessionValidatorStub.Valid);

        await Should.ThrowAsync<AuthorizationException>(() => behavior.Handle(
            new EmptyRolesRequest(), _ => Task.FromResult("ran"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AC5_ViewerWrite_IsRefusedByPipeline()
    {
        var behavior = new AuthorizationBehavior<CreateCustomerCommand, CustomerResponse>(new TestCurrentUser(_organizationId, Role.Viewer), SessionValidatorStub.Valid);

        var exception = await Should.ThrowAsync<AuthorizationException>(() => behavior.Handle(
            new CreateCustomerCommand("Yeni Müşteri", null),
            _ => throw new InvalidOperationException("handler must not run"),
            TestContext.Current.CancellationToken));
        exception.Message.ShouldBe(SecurityMessages.NotAuthorized);
    }

    [Theory]
    [InlineData(Role.Owner)]
    [InlineData(Role.Sales)]
    public async Task DeclaredRole_RunsTheRequest(Role role)
    {
        var behavior = new AuthorizationBehavior<CreateCustomerCommand, CustomerResponse>(new TestCurrentUser(_organizationId, role), SessionValidatorStub.Valid);
        var response = new CustomerResponse(Guid.NewGuid(), "x", null, DateTimeOffset.UnixEpoch, null);

        var result = await behavior.Handle(new CreateCustomerCommand("x", null), _ => Task.FromResult(response), TestContext.Current.CancellationToken);

        result.ShouldBe(response);
    }

    [Fact]
    public async Task SecuredRequest_WithoutSignedInUser_FailsAuthentication()
    {
        var behavior = new AuthorizationBehavior<CreateCustomerCommand, CustomerResponse>(TestCurrentUser.Anonymous, SessionValidatorStub.Valid);

        await Should.ThrowAsync<AuthenticationFailedException>(() => behavior.Handle(
            new CreateCustomerCommand("x", null),
            _ => throw new InvalidOperationException("handler must not run"),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AnonymousRequest_RunsWithoutUser()
    {
        var behavior = new AuthorizationBehavior<OpenRequest, string>(TestCurrentUser.Anonymous, SessionValidatorStub.Valid);

        var result = await behavior.Handle(new OpenRequest(), _ => Task.FromResult("ran"), TestContext.Current.CancellationToken);

        result.ShouldBe("ran");
    }

    [Fact]
    public async Task AC8_StaleVersion_401_BeforeRoleCheck()
    {
        // An old Viewer token whose user now holds another role: the role check alone would say 403; the ended session says 401.
        var validator = SessionValidatorStub.Ended;
        var behavior = new AuthorizationBehavior<CreateCustomerCommand, CustomerResponse>(new TestCurrentUser(_organizationId, Role.Viewer), validator);

        var exception = await Should.ThrowAsync<AuthenticationFailedException>(() => behavior.Handle(
            new CreateCustomerCommand("x", null),
            _ => throw new InvalidOperationException("handler must not run"),
            TestContext.Current.CancellationToken));

        exception.Message.ShouldBe(SecurityMessages.SessionEnded);
        validator.Calls.ShouldBe(1);
    }

    [Fact]
    public async Task AC8_AnonymousRequest_DoesNotCheckTheSession()
    {
        var validator = SessionValidatorStub.Ended;
        var behavior = new AuthorizationBehavior<OpenRequest, string>(TestCurrentUser.Anonymous, validator);

        (await behavior.Handle(new OpenRequest(), _ => Task.FromResult("ran"), TestContext.Current.CancellationToken)).ShouldBe("ran");
        validator.Calls.ShouldBe(0);
    }

    public sealed record UndeclaredRequest : IRequest<string>;

    public sealed record EmptyRolesRequest : IRequest<string>, ISecuredRequest
    {
        public string[] Roles => [];
    }

    public sealed record OpenRequest : IRequest<string>, IAnonymousRequest;
}
