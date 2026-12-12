using System.Net;
using System.Net.Http.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

[Trait("Category", "Integration")]
public class AuthorizationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC5_ViewerWrite_Gets403()
    {
        var viewer = await factory.SignedInClientAsync(SeededUsers.BoreasViewer, factory.ViewerPassword);
        var before = await factory.CustomersOfAsync(SeededUsers.BoreasName);
        var target = before.First();

        await (await viewer.PostAsJsonAsync("/api/customers", new { title = "Görüntüleyici yazamaz", contact = (string?)null }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await viewer.PutAsJsonAsync($"/api/customers/{target.Id}", new { title = "Değişti", contact = (string?)null }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await viewer.DeleteAsync($"/api/customers/{target.Id}", Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden);

        // Nothing changed.
        var after = await factory.CustomersOfAsync(SeededUsers.BoreasName);
        after.Select(c => (c.Id, c.Title)).ShouldBe(before.Select(c => (c.Id, c.Title)), ignoreOrder: true);
    }

    [Fact]
    public async Task AC5_ViewerInvalidWrite_Gets403NotValidationError()
    {
        var viewer = await factory.SignedInClientAsync(SeededUsers.BoreasViewer, factory.ViewerPassword);

        await (await viewer.PostAsJsonAsync("/api/customers", new { title = "", contact = (string?)null }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AC5_ViewerRead_IsAllowed()
    {
        var viewer = await factory.SignedInClientAsync(SeededUsers.BoreasViewer, factory.ViewerPassword);

        var response = await viewer.GetAsync("/api/customers", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.ReadJsonAsync()).GetProperty("items").GetArrayLength().ShouldBe(3);
    }
}
