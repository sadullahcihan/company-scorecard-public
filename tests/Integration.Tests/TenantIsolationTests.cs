using System.Net;
using System.Net.Http.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-4 through HTTP on PostgreSQL, organizations A (Boreas) and B (Kuzey).</summary>
[Trait("Category", "Integration")]
public class TenantIsolationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC4_CrossTenant_ListReadUpdateDelete()
    {
        var ownerOfA = await factory.SignedInClientAsync(SeededUsers.BoreasOwner, factory.OwnerPassword);
        var customersOfA = await factory.CustomersOfAsync(SeededUsers.BoreasName);
        var customerOfB = (await factory.CustomersOfAsync(SeededUsers.KuzeyName)).First();

        // List: only A's customers.
        var list = await (await ownerOfA.GetAsync("/api/customers?pageSize=100", Ct)).ReadJsonAsync();
        var listedIds = list.GetProperty("items").EnumerateArray().Select(c => c.GetProperty("id").GetGuid()).ToList();
        listedIds.ShouldBe(customersOfA.Select(c => c.Id), ignoreOrder: true);
        list.GetProperty("count").GetInt32().ShouldBe(customersOfA.Count);

        // Read, update, delete B's customer by its id: as if it does not exist.
        await (await ownerOfA.GetAsync($"/api/customers/{customerOfB.Id}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound);
        await (await ownerOfA.PutAsJsonAsync($"/api/customers/{customerOfB.Id}", new { title = "Ele geçirildi", contact = "x" }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound);
        await (await ownerOfA.DeleteAsync($"/api/customers/{customerOfB.Id}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound);

        // B's customer is untouched.
        var afterwards = (await factory.CustomersOfAsync(SeededUsers.KuzeyName)).Single(c => c.Id == customerOfB.Id);
        afterwards.Title.ShouldBe(customerOfB.Title);
        afterwards.Contact.ShouldBe(customerOfB.Contact);

        // The not-found answer is the same as for an id that never existed.
        var unknown = await (await ownerOfA.GetAsync($"/api/customers/{Guid.NewGuid()}", Ct)).ReadJsonAsync();
        var foreign = await (await ownerOfA.GetAsync($"/api/customers/{customerOfB.Id}", Ct)).ReadJsonAsync();
        foreign.GetProperty("detail").GetString().ShouldBe(unknown.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task AC4_OrganizationIdInBodyOrQuery_IsIgnored()
    {
        var ownerOfA = await factory.SignedInClientAsync(SeededUsers.BoreasOwner, factory.OwnerPassword);
        var organizationB = await factory.QueryDatabaseAsync(context =>
            Task.FromResult(context.Organizations.Single(o => o.Name == SeededUsers.KuzeyName).Id));

        var created = await ownerOfA.PostAsJsonAsync(
            $"/api/customers?organizationId={organizationB}",
            new { title = "Gövdede başka kurum", contact = (string?)null, organizationId = organizationB },
            Ct);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var createdId = (await created.ReadJsonAsync()).GetProperty("id").GetGuid();

        (await factory.CustomersOfAsync(SeededUsers.BoreasName)).ShouldContain(c => c.Id == createdId);
        (await factory.CustomersOfAsync(SeededUsers.KuzeyName)).ShouldNotContain(c => c.Id == createdId);

        // A query-string organization does not switch the tenant of a read either.
        var list = await (await ownerOfA.GetAsync($"/api/customers?organizationId={organizationB}&pageSize=100", Ct)).ReadJsonAsync();
        var customersOfB = (await factory.CustomersOfAsync(SeededUsers.KuzeyName)).Select(c => c.Id).ToHashSet();
        list.GetProperty("items").EnumerateArray().ShouldNotContain(c => customersOfB.Contains(c.GetProperty("id").GetGuid()));

        // And B does not see A's new customer.
        var ownerOfB = await factory.SignedInClientAsync(SeededUsers.KuzeyOwner, factory.OwnerPassword);
        await (await ownerOfB.GetAsync($"/api/customers/{createdId}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AC4_OrganizationIdInPutBody_IsIgnored()
    {
        var ownerOfA = await factory.SignedInClientAsync(SeededUsers.BoreasOwner, factory.OwnerPassword);
        var organizationB = await factory.QueryDatabaseAsync(context =>
            Task.FromResult(context.Organizations.Single(o => o.Name == SeededUsers.KuzeyName).Id));
        var created = await (await ownerOfA.PostAsJsonAsync("/api/customers", new { title = "Taşınmak İstenen", contact = "Ali" }, Ct)).ReadJsonAsync();
        var id = created.GetProperty("id").GetGuid();

        var updated = await ownerOfA.PutAsJsonAsync(
            $"/api/customers/{id}",
            new { title = "Taşınmak İstenen (güncel)", contact = "Ali", organizationId = organizationB },
            Ct);

        updated.StatusCode.ShouldBe(HttpStatusCode.OK);
        var stored = (await factory.CustomersOfAsync(SeededUsers.BoreasName)).Single(c => c.Id == id);
        stored.Title.ShouldBe("Taşınmak İstenen (güncel)");
        stored.OrganizationId.ShouldNotBe(organizationB);
        (await factory.CustomersOfAsync(SeededUsers.KuzeyName)).ShouldNotContain(c => c.Id == id);
    }

    [Fact]
    public async Task AC4_OwnOrganization_CanReadUpdateAndDeleteItsCustomer()
    {
        var ownerOfA = await factory.SignedInClientAsync(SeededUsers.BoreasOwner, factory.OwnerPassword);
        var created = await (await ownerOfA.PostAsJsonAsync("/api/customers", new { title = "Geçici Müşteri", contact = "Ali" }, Ct)).ReadJsonAsync();
        var id = created.GetProperty("id").GetGuid();

        (await ownerOfA.GetAsync($"/api/customers/{id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await (await ownerOfA.PutAsJsonAsync($"/api/customers/{id}", new { title = "Kalıcı Müşteri", contact = "Ali" }, Ct)).ReadJsonAsync();
        updated.GetProperty("title").GetString().ShouldBe("Kalıcı Müşteri");
        (await ownerOfA.DeleteAsync($"/api/customers/{id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ownerOfA.GetAsync($"/api/customers/{id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
