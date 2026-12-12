using CompanyScorecard.Application.Features.Customers.Commands.Create;
using CompanyScorecard.Application.Features.Customers.Dtos;
using CompanyScorecard.Application.Pipelines;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Application.Tests.TestDoubles;
using CompanyScorecard.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using NArchitecture.Core.Application.Pipelines.Validation;
using NArchitecture.Core.CrossCuttingConcerns.Exception.Types;
using NArchitecture.Core.Mediator;
using NSubstitute;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Architecture;

/// <summary>AC-8, forbidden dependency 6 / known trap T-6: authorization → validation → transaction → logging.</summary>
[Trait("Category", "Architecture")]
public class PipelineOrderTests
{
    [Fact]
    public void Rule6_PipelineBehaviors_AreRegisteredInTheFixedOrder()
    {
        var services = new ServiceCollection().AddApplicationServices();

        var behaviors = services
            .Where(d => d.ServiceType == typeof(IPipelineBehavior<,>))
            .Select(d => d.ImplementationType)
            .ToList();

        behaviors.ShouldBe(
        [
            typeof(AuthorizationBehavior<,>),
            typeof(RequestValidationBehavior<,>),
            typeof(TransactionBehavior<,>),
            typeof(LoggingBehavior<,>),
        ]);
    }

    [Fact]
    public void Rule6_ResolvedPipelineForAWrite_RunsInTheFixedOrder()
    {
        using var provider = BuildProvider(new TestCurrentUser(Guid.NewGuid(), Role.Owner));
        using var scope = provider.CreateScope();

        var resolved = scope.ServiceProvider
            .GetServices<IPipelineBehavior<CreateCustomerCommand, CustomerResponse>>()
            .Select(b => b.GetType().GetGenericTypeDefinition())
            .ToList();

        resolved.ShouldBe(
        [
            typeof(AuthorizationBehavior<,>),
            typeof(RequestValidationBehavior<,>),
            typeof(TransactionBehavior<,>),
            typeof(LoggingBehavior<,>),
        ]);
    }

    [Fact]
    public async Task Rule6_UnauthorizedInvalidRequest_GetsAuthorizationErrorNotValidationError()
    {
        using var provider = BuildProvider(new TestCurrentUser(Guid.NewGuid(), Role.Viewer));
        using var scope = provider.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        // Empty title is invalid; a Viewer may not write. Authorization must answer first.
        await Should.ThrowAsync<AuthorizationException>(() =>
            sender.Send(new CreateCustomerCommand("", null), TestContext.Current.CancellationToken));
    }

    private static ServiceProvider BuildProvider(ICurrentUser currentUser)
    {
        var services = new ServiceCollection().AddApplicationServices();
        services.AddLogging();
        services.AddSingleton(currentUser);
        services.AddSingleton<ISessionValidator>(SessionValidatorStub.Valid);
        services.AddSingleton(Substitute.For<ICustomerRepository>());
        services.AddSingleton(Substitute.For<IUserRepository>());
        services.AddSingleton(Substitute.For<IOrganizationRepository>());
        services.AddSingleton(Substitute.For<IAccessTokenFactory>());
        return services.BuildServiceProvider();
    }
}
