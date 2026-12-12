using System.Reflection;
using CompanyScorecard.Application;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Domain.Common;
using CompanyScorecard.Infrastructure;
using CompanyScorecard.Persistence;
using CompanyScorecard.WebAPI.Endpoints;
using NetArchTest.Rules;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Architecture;

/// <summary>
/// Spec 0017, requirement 13 and AC-11 (replaces spec 0013 CB-1's "one allowed reference"): the legacy HMAC-SHA512 check is gone,
/// so no production type references HMAC-SHA512 or NArchitecture.Core.Security hashing at all, and the legacy types are deleted.
/// </summary>
[Trait("Category", "Architecture")]
public class PasswordFormatRulesTests
{
    private static readonly Assembly[] _production =
    [
        typeof(Entity).Assembly,
        typeof(ApplicationServiceRegistration).Assembly,
        typeof(PersistenceServiceRegistration).Assembly,
        typeof(InfrastructureServiceRegistration).Assembly,
        typeof(AuthEndpoints).Assembly,
    ];

    [Fact]
    public void AC11_NoProductionType_ReferencesHmacSha512_OrCoreHashing()
    {
        var hmac = Types.InAssemblies(_production)
            .ShouldNot().HaveDependencyOnAny("System.Security.Cryptography.HMACSHA512", "System.Security.Cryptography.HMAC")
            .GetResult();
        var coreHashing = Types.InAssemblies(_production)
            .ShouldNot().HaveDependencyOn("NArchitecture.Core.Security.Hashing")
            .GetResult();

        hmac.IsSuccessful.ShouldBeTrue(Failing(hmac));
        coreHashing.IsSuccessful.ShouldBeTrue(Failing(coreHashing));
    }

    [Fact]
    public void AC11_LegacyCredentialType_AndLegacyKind_NoLongerExist()
    {
        Types.InAssemblies(_production).That().HaveName("LegacyHmacSha512Credential").GetTypes().ShouldBeEmpty();
        Enum.GetNames<PasswordCredentialKind>().ShouldBe(["Unrecognised", "IdentityV3"], ignoreOrder: true);
        typeof(PasswordCredentialFormat).GetField("LegacyHashLength").ShouldBeNull();
    }

    private static string Failing(NetArchTest.Rules.TestResult result) =>
        result.IsSuccessful ? string.Empty : "Violations: " + string.Join(", ", result.FailingTypeNames ?? []);
}
