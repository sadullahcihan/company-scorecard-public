using System.Runtime.CompilerServices;
using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Auth.Commands.ChangeOwnPassword;
using CompanyScorecard.Application.Features.Auth.Commands.Login;
using CompanyScorecard.Domain.Enums;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-5: every request type declares its roles; nothing runs by default.</summary>
[Trait("Category", "Unit")]
public class DefaultDenyTests
{
    private static readonly Type[] _allowedAnonymousRequests = [typeof(LoginCommand)];

    // Writes Viewer may make, each with its reason. Spec 0017 requirement 16: every role changes its own password (own account only,
    // user and organization from the session); the change is transactional so credential, flag and event commit together (plan A-2).
    private static readonly Dictionary<Type, string> _viewerWritesOwnAccount = new()
    {
        [typeof(ChangeOwnPasswordCommand)] = "spec 0017 R16: every role changes its own password",
    };

    public static TheoryData<Type> RequestTypes()
    {
        var data = new TheoryData<Type>();
        foreach (var type in typeof(ApplicationServiceRegistration).Assembly.GetTypes()
                     .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IBaseRequest).IsAssignableFrom(t))
                     .OrderBy(t => t.FullName, StringComparer.Ordinal))
        {
            data.Add(type);
        }

        return data;
    }

    [Fact]
    public void AC5_RequestTypes_AreDiscovered()
    {
        // Guards the reflection below: an empty set would make every other assertion vacuous.
        RequestTypes().Count.ShouldBeGreaterThanOrEqualTo(7);
    }

    [Theory]
    [MemberData(nameof(RequestTypes))]
    public void AC5_EveryRequest_DeclaresRoles(Type requestType)
    {
        if (typeof(IAnonymousRequest).IsAssignableFrom(requestType))
        {
            _allowedAnonymousRequests.ShouldContain(requestType, $"{requestType.Name} is anonymous but not on the allow-list.");
            return;
        }

        typeof(ISecuredRequest).IsAssignableFrom(requestType)
            .ShouldBeTrue($"{requestType.Name} declares no role list (ISecuredRequest) — default deny would refuse it.");

        var roles = RolesOf(requestType);
        roles.ShouldNotBeEmpty($"{requestType.Name} declares an empty role list.");
        roles.ShouldAllBe(role => Enum.GetNames<Role>().Contains(role));
    }

    [Theory]
    [MemberData(nameof(RequestTypes))]
    public void AC5_NoWriteRequest_AllowsViewer(Type requestType)
    {
        if (!typeof(ITransactionalRequest).IsAssignableFrom(requestType))
        {
            return;
        }

        if (_viewerWritesOwnAccount.ContainsKey(requestType))
        {
            return;
        }

        RolesOf(requestType).ShouldNotContain(nameof(Role.Viewer), $"{requestType.Name} is a write and must not allow Viewer.");
    }

    [Fact]
    public void AC5_ViewerWriteExceptions_AreTransactionalAndAllowViewer()
    {
        // The list stays exact: an entry that is no longer a write, or no longer lets Viewer in, is removed, not kept as a blanket pass.
        foreach (var (requestType, reason) in _viewerWritesOwnAccount)
        {
            reason.ShouldNotBeNullOrWhiteSpace();
            typeof(ITransactionalRequest).IsAssignableFrom(requestType).ShouldBeTrue($"{requestType.Name} is listed as a write.");
            RolesOf(requestType).ShouldContain(nameof(Role.Viewer), $"{requestType.Name} is listed because Viewer may make it.");
        }
    }

    [Fact]
    public void AC5_OnlyLoginIsAnonymous()
    {
        var anonymous = typeof(ApplicationServiceRegistration).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IAnonymousRequest).IsAssignableFrom(t));
        anonymous.ShouldBe(_allowedAnonymousRequests, ignoreOrder: true);
    }

    private static string[] RolesOf(Type requestType) =>
        ((ISecuredRequest)RuntimeHelpers.GetUninitializedObject(requestType)).Roles;
}
