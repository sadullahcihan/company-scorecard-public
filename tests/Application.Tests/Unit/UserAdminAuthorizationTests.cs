using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Users.Commands.AddUser;
using CompanyScorecard.Application.Features.Users.Commands.ChangeUserRole;
using CompanyScorecard.Application.Features.Users.Commands.DeactivateUser;
using CompanyScorecard.Application.Features.Users.Commands.ReactivateUser;
using CompanyScorecard.Application.Features.Users.Commands.ResetUserPassword;
using CompanyScorecard.Domain.Enums;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-12 at the role-list level (the routes are proven in the integration tests): every user write is Owner-only and transactional.</summary>
[Trait("Category", "Unit")]
public class UserAdminAuthorizationTests
{
    private static readonly Type[] _writes = [typeof(AddUserCommand), typeof(ChangeUserRoleCommand), typeof(DeactivateUserCommand), typeof(ReactivateUserCommand), typeof(ResetUserPasswordCommand)];

    [Fact]
    public void UserWrites_AreOwnerOnly_AndTransactional()
    {
        var requests = typeof(ApplicationServiceRegistration).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, Namespace: not null }
                && t.Namespace.StartsWith("CompanyScorecard.Application.Features.Users", StringComparison.Ordinal)
                && typeof(ISecuredRequest).IsAssignableFrom(t))
            .ToList();

        requests.OrderBy(t => t.Name).ShouldBe(_writes.OrderBy(t => t.Name)); // guards the reflection: a fifth request must be named here
        foreach (var request in requests)
        {
            var roles = ((ISecuredRequest)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(request)).Roles;
            roles.ShouldBe([nameof(Role.Owner)], $"{request.Name} must be Owner-only.");
            typeof(ITransactionalRequest).IsAssignableFrom(request).ShouldBeTrue($"{request.Name} must run in the transaction that holds the lock.");
        }
    }
}
