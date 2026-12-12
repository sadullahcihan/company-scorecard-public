using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Auth.Commands.ChangeOwnPassword;
using CompanyScorecard.Application.Features.Auth.Queries.GetMe;
using NetArchTest.Rules;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Architecture;

/// <summary>Spec 0017, requirement 6 and plan R4: the allow-list of a restricted session is exactly the identity read and the password change.</summary>
[Trait("Category", "Architecture")]
public class RestrictedSessionRulesTests
{
    [Fact]
    public void AC4_OnlyGetMeAndChangeOwnPassword_CarryTheMarker()
    {
        var marked = Types.InAssembly(typeof(IAllowedDuringPasswordChange).Assembly)
            .That().ImplementInterface(typeof(IAllowedDuringPasswordChange))
            .GetTypes()
            .Select(t => t.FullName)
            .Order(StringComparer.Ordinal);

        marked.ShouldBe(new[] { typeof(ChangeOwnPasswordCommand).FullName, typeof(GetMeQuery).FullName }.Order(StringComparer.Ordinal));
    }
}
