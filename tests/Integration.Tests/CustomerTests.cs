using System.Net;
using System.Net.Http.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-3: customers added from the quote form — tags, Turkish case-insensitive unique title, delete guard.</summary>
[Trait("Category", "Integration")]
public class CustomerTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC3_NewCustomerWithTags_IsReturnedAndSelectableForAQuote()
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);

        var response = await sales.PostAsJsonAsync("/api/customers", new { title = "  Yeni Müşteri A.Ş. ", contact = "Ali Veli", tags = new[] { "enerji", " Enerji ", "", "yeni" } }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var customer = await response.ReadJsonAsync();
        customer.GetProperty("title").GetString().ShouldBe("Yeni Müşteri A.Ş.");
        customer.GetProperty("tags").EnumerateArray().Select(t => t.GetString()).ShouldBe(["enerji", "yeni"]);

        // The customer is readable with its tags and can be chosen for a quote.
        var id = customer.GetProperty("id").GetGuid();
        var read = await (await sales.GetAsync($"/api/customers/{id}", Ct)).ReadJsonAsync();
        read.GetProperty("tags").GetArrayLength().ShouldBe(2);
        var quote = await sales.CreateQuoteAsync(factory, id);
        quote.GetProperty("customer").GetProperty("title").GetString().ShouldBe("Yeni Müşteri A.Ş.");
    }

    [Fact]
    public async Task AC3_CustomerWithoutTags_HasAnEmptyTagList()
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);

        var customer = await (await sales.PostAsJsonAsync("/api/customers", new { title = "Etiketsiz", contact = (string?)null }, Ct)).ReadJsonAsync();

        customer.GetProperty("tags").GetArrayLength().ShouldBe(0);
    }

    [Theory]
    [InlineData("TKF Müşteri Ltd.", "tkf müşteri ltd.")]
    [InlineData("İstanbul Metal", "istanbul metal")]
    [InlineData("ISPARTA Gül", "ısparta gül")]
    [InlineData("ışık Mühendislik", "IŞIK MÜHENDİSLİK")]
    public async Task AC3_DuplicateCustomerTitleInOtherCase_IsRefused(string first, string other)
    {
        var owner = await factory.SignedInAsAsync(SeededUsers.BoreasOwner);
        (await owner.PostAsJsonAsync("/api/customers", new { title = first, contact = (string?)null }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Created);
        var before = (await factory.CustomersOfAsync(SeededUsers.BoreasName)).Count;

        var response = await owner.PostAsJsonAsync("/api/customers", new { title = other, contact = (string?)null }, Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        (await response.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe("Bu adla kayıtlı bir müşteri zaten var.");
        (await factory.CustomersOfAsync(SeededUsers.BoreasName)).Count.ShouldBe(before);
    }

    [Fact]
    public async Task AC3_TurkishLetters_AreNotFoldedLikeInvariantOnes()
    {
        // Turkish: I lower-cases to ı and İ to i, so "IŞIK" and "İŞİK" are two different names
        // (an invariant fold would wrongly treat them as one).
        var owner = await factory.SignedInAsAsync(SeededUsers.BoreasOwner);

        (await owner.PostAsJsonAsync("/api/customers", new { title = "IŞIK Yapı", contact = (string?)null }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await owner.PostAsJsonAsync("/api/customers", new { title = "İŞİK Yapı", contact = (string?)null }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task AC3_TheSameTitleInAnotherOrganization_IsFine()
    {
        var ownerA = await factory.SignedInAsAsync(SeededUsers.BoreasOwner);
        var ownerB = await factory.SignedInAsAsync(SeededUsers.KuzeyOwner);

        (await ownerA.PostAsJsonAsync("/api/customers", new { title = "Ortak Ad A.Ş.", contact = (string?)null }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await ownerB.PostAsJsonAsync("/api/customers", new { title = "ORTAK AD A.Ş.", contact = (string?)null }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task AC3_RenamingToAnotherCustomersTitle_IsRefused_AndKeepingYourOwnIsFine()
    {
        var owner = await factory.SignedInAsAsync(SeededUsers.BoreasOwner);
        var one = await (await owner.PostAsJsonAsync("/api/customers", new { title = "Bir Numara", contact = (string?)null }, Ct)).ReadJsonAsync();
        await owner.PostAsJsonAsync("/api/customers", new { title = "İki Numara", contact = (string?)null }, Ct);
        var id = one.GetProperty("id").GetGuid();

        await (await owner.PutAsJsonAsync($"/api/customers/{id}", new { title = "İKİ NUMARA", contact = (string?)null }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest);

        var sameTitleNewCase = await owner.PutAsJsonAsync($"/api/customers/{id}", new { title = "BİR NUMARA", contact = "yeni", tags = new[] { "x" } }, Ct);
        sameTitleNewCase.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await sameTitleNewCase.ReadJsonAsync()).GetProperty("tags").EnumerateArray().Select(t => t.GetString()).ShouldBe(["x"]);
    }

    [Fact]
    public async Task AC3_DeleteCustomerWithQuotes_IsRefused()
    {
        var owner = await factory.SignedInAsAsync(SeededUsers.BoreasOwner);
        var customer = await (await owner.PostAsJsonAsync("/api/customers", new { title = "Teklifli Müşteri", contact = (string?)null }, Ct)).ReadJsonAsync();
        var id = customer.GetProperty("id").GetGuid();
        await owner.CreateQuoteAsync(factory, id);

        var response = await owner.DeleteAsync($"/api/customers/{id}", Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        (await response.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe("Teklifi olan müşteri silinemez.");
        (await owner.GetAsync($"/api/customers/{id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AC3_DeleteCustomerWithoutQuotes_StillWorks()
    {
        var owner = await factory.SignedInAsAsync(SeededUsers.BoreasOwner);
        var customer = await (await owner.PostAsJsonAsync("/api/customers", new { title = "Teklifsiz Müşteri", contact = (string?)null }, Ct)).ReadJsonAsync();

        (await owner.DeleteAsync($"/api/customers/{customer.GetProperty("id").GetGuid()}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Theory]
    [InlineData(11, 5)]
    [InlineData(1, 41)]
    public async Task AC3_TooManyOrTooLongTags_AreRefused(int count, int length)
    {
        var owner = await factory.SignedInAsAsync(SeededUsers.BoreasOwner);
        var tags = Enumerable.Range(0, count).Select(i => new string((char)('a' + (i % 26)), length)).ToArray();

        await (await owner.PostAsJsonAsync("/api/customers", new { title = $"Etiket {count}/{length}", contact = (string?)null, tags }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest);
    }
}
