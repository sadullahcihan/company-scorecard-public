using CompanyScorecard.Integration.Tests.Infrastructure;
using NetArchTest.Rules;
using Shouldly;

namespace CompanyScorecard.Integration.Tests;

/// <summary>
/// Spec 0017, requirement 13 (replaces spec 0013 CB-1's "only TestCredentials.Legacy"): no test helper writes the legacy format any more,
/// so no type in the test assembly uses the Core hashing helper and <see cref="TestCredentials"/> has no legacy writer.
/// </summary>
[Trait("Category", "Architecture")]
public class TestCredentialRulesTests
{
    [Fact]
    public void AC11_NoTestType_UsesCoreHashing_NoLegacyHelper()
    {
        var tests = typeof(TestCredentials).Assembly;

        var result = Types.InAssembly(tests)
            .ShouldNot().HaveDependencyOn("NArchitecture.Core.Security.Hashing")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue("Types still using the legacy hashing: " + string.Join(", ", result.FailingTypeNames ?? []));
        typeof(TestCredentials).GetMethod("Legacy").ShouldBeNull();
    }
}
