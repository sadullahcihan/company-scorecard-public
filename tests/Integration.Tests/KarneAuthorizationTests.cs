using System.Net;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-9: all four roles read the Karne; no session is 401; an unknown or missing period is a 400 ProblemDetails.</summary>
[Trait("Category", "Integration")]
public class KarneAuthorizationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    public static TheoryData<string> Roles() => new("Owner", "Sales", "Finance", "Viewer");

    [Theory]
    [MemberData(nameof(Roles))]
    public async Task AC9_EachRole_Gets200(string role)
    {
        factory.Clock.SetUtcNow(KarneTestData.KarneNow);
        var organization = await factory.CreateOrganizationAsync("ac9");
        var email = role switch
        {
            "Owner" => organization.OwnerEmail,
            "Sales" => organization.SalesEmail,
            "Finance" => organization.FinanceEmail,
            _ => organization.ViewerEmail,
        };
        var client = await factory.SignedInAsync(email);

        var karne = await client.GetKarneAsync("month");

        karne.GetProperty("period").GetProperty("label").GetString().ShouldBe("Aralık 2026");
        karne.GetProperty("quoteCount").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task AC9_NoSession_Gets401()
    {
        var response = await factory.CreateClient().GetAsync("/api/scorecard/karne?period=quarter", Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?period=")]
    [InlineData("?period=week")]
    [InlineData("?period=Quarter")]
    [InlineData("?period=2026")]
    public async Task AC9_UnknownOrMissingPeriod_Gets400ProblemDetails(string query)
    {
        factory.Clock.SetUtcNow(KarneTestData.KarneNow);
        var organization = await factory.CreateOrganizationAsync("ac9p");
        var client = await factory.SignedInAsync(organization.ViewerEmail);

        var response = await client.GetAsync($"/api/scorecard/karne{query}", Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        var errors = await response.FieldErrorsAsync();
        errors["Period"].ShouldBe(["Dönem geçersiz: ay, çeyrek veya yıl seçilmeli."]);
    }
}
