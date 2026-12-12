using System.Reflection;
using CompanyScorecard.Domain.Common;
using CompanyScorecard.Infrastructure;
using CompanyScorecard.Persistence;
using CompanyScorecard.WebAPI.Endpoints;
using NetArchTest.Rules;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Architecture;

/// <summary>AC-8: forbidden dependencies 1–4 of docs/architecture.md.</summary>
[Trait("Category", "Architecture")]
public class LayerDependencyTests
{
    private const string DomainNamespace = "CompanyScorecard.Domain";
    private const string ApplicationNamespace = "CompanyScorecard.Application";
    private const string PersistenceNamespace = "CompanyScorecard.Persistence";
    private const string InfrastructureNamespace = "CompanyScorecard.Infrastructure";
    private const string WebApiNamespace = "CompanyScorecard.WebAPI";

    private static readonly Assembly _domain = typeof(Entity).Assembly;
    private static readonly Assembly _application = typeof(ApplicationServiceRegistration).Assembly;
    private static readonly Assembly _persistence = typeof(PersistenceServiceRegistration).Assembly;
    private static readonly Assembly _infrastructure = typeof(InfrastructureServiceRegistration).Assembly;
    private static readonly Assembly _webApi = typeof(AuthEndpoints).Assembly;

    [Fact]
    public void Rule1_Domain_ReferencesNoOtherProjectAndNoFrameworkPackage()
    {
        var result = Types.InAssembly(_domain).ShouldNot().HaveDependencyOnAny(
            ApplicationNamespace, PersistenceNamespace, InfrastructureNamespace, WebApiNamespace,
            "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "NArchitecture", "FluentValidation", "Riok.Mapperly", "Npgsql")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Failing(result));
        _domain.GetReferencedAssemblies().Select(a => a.Name!)
            .ShouldAllBe(name => name.StartsWith("System", StringComparison.Ordinal) || name == "netstandard" || name == "mscorlib");
    }

    [Fact]
    public void Rule2_Application_ReferencesOnlyDomainAndLibraries()
    {
        var result = Types.InAssembly(_application).ShouldNot().HaveDependencyOnAny(
            PersistenceNamespace, InfrastructureNamespace, WebApiNamespace, "Microsoft.AspNetCore", "Npgsql")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Failing(result));
        _application.GetReferencedAssemblies().Select(a => a.Name!)
            .ShouldNotContain(name => name.StartsWith(PersistenceNamespace, StringComparison.Ordinal)
                || name.StartsWith(InfrastructureNamespace, StringComparison.Ordinal)
                || name.StartsWith(WebApiNamespace, StringComparison.Ordinal));
    }

    [Fact]
    public void Rule3_Persistence_DoesNotReferenceInfrastructure()
    {
        var result = Types.InAssembly(_persistence).ShouldNot().HaveDependencyOn(InfrastructureNamespace).GetResult();

        result.IsSuccessful.ShouldBeTrue(Failing(result));
        _persistence.GetReferencedAssemblies().Select(a => a.Name!).ShouldNotContain(InfrastructureNamespace);
    }

    [Fact]
    public void Rule3_Infrastructure_DoesNotReferencePersistence()
    {
        var result = Types.InAssembly(_infrastructure).ShouldNot().HaveDependencyOn(PersistenceNamespace).GetResult();

        result.IsSuccessful.ShouldBeTrue(Failing(result));
        _infrastructure.GetReferencedAssemblies().Select(a => a.Name!).ShouldNotContain(PersistenceNamespace);
    }

    [Fact]
    public void Rule4_WebApiEndpoints_OnlySendMediatorRequests()
    {
        // Endpoints may use request/response types and the mediator — never data access, domain
        // entities, repositories, business rules or handlers' services.
        var ruleNamespaces = _application.GetTypes()
            .Select(t => t.Namespace)
            .OfType<string>()
            .Where(ns => ns.EndsWith(".Rules", StringComparison.Ordinal))
            .Distinct();
        string[] forbidden =
        [
            PersistenceNamespace, InfrastructureNamespace, DomainNamespace,
            $"{ApplicationNamespace}.Services", "Microsoft.EntityFrameworkCore", "Npgsql", .. ruleNamespaces,
        ];

        var result = Types.InAssembly(_webApi).That().ResideInNamespace($"{WebApiNamespace}.Endpoints")
            .ShouldNot().HaveDependencyOnAny(forbidden)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Failing(result));
        Types.InAssembly(_webApi).That().ResideInNamespace($"{WebApiNamespace}.Endpoints").GetTypes().ShouldNotBeEmpty();
    }

    private static string Failing(NetArchTest.Rules.TestResult result) =>
        "Violating types: " + string.Join(", ", result.FailingTypeNames ?? []);
}
