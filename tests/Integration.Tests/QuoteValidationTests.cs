using System.Net;
using System.Net.Http.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-2: invalid input returns a 400 ProblemDetails with a message per field.</summary>
[Trait("Category", "Integration")]
public class QuoteValidationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    public static TheoryData<string, string, string> InvalidBodies() => new()
    {
        { "customer missing", """{"title":"T","amount":100,"validUntil":"2026-12-31"}""", "CustomerId|Müşteri seçilmeli." },
        { "title missing", """{"customerId":"{C}","amount":100,"validUntil":"2026-12-31"}""", "Title|Başlık gerekli." },
        { "title blank", """{"customerId":"{C}","title":"   ","amount":100,"validUntil":"2026-12-31"}""", "Title|Başlık gerekli." },
        { "amount missing", """{"customerId":"{C}","title":"T","validUntil":"2026-12-31"}""", "Amount|Tutar geçerli bir sayı olmalı." },
        { "amount not a number", """{"customerId":"{C}","title":"T","amount":"yüz bin","validUntil":"2026-12-31"}""", "Amount|Tutar geçerli bir sayı olmalı." },
        { "amount null", """{"customerId":"{C}","title":"T","amount":null,"validUntil":"2026-12-31"}""", "Amount|Tutar geçerli bir sayı olmalı." },
        { "amount zero", """{"customerId":"{C}","title":"T","amount":0,"validUntil":"2026-12-31"}""", "Amount|Tutar sıfırdan büyük olmalı." },
        { "amount negative", """{"customerId":"{C}","title":"T","amount":-5,"validUntil":"2026-12-31"}""", "Amount|Tutar sıfırdan büyük olmalı." },
        { "amount over maximum", """{"customerId":"{C}","title":"T","amount":1000000000,"validUntil":"2026-12-31"}""", "Amount|Tutar en fazla 999.999.999,99 olabilir." },
        { "amount absurdly large", """{"customerId":"{C}","title":"T","amount":1e40,"validUntil":"2026-12-31"}""", "Amount|Tutar en fazla 999.999.999,99 olabilir." },
        { "amount three decimals", """{"customerId":"{C}","title":"T","amount":10.123,"validUntil":"2026-12-31"}""", "Amount|Tutar en fazla iki ondalık basamak içerebilir." },
        { "validity missing", """{"customerId":"{C}","title":"T","amount":100}""", "ValidUntil|Geçerlilik tarihi gerekli." },
        { "validity before today", """{"customerId":"{C}","title":"T","amount":100,"validUntil":"2026-11-30"}""", "ValidUntil|Geçerlilik tarihi bugünden önce olamaz." },
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task AC2_InvalidQuote_Returns400WithMessagePerField(string caseName, string bodyTemplate, string expected)
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);
        var (property, message) = (expected.Split('|')[0], expected.Split('|')[1]);
        var before = (await factory.QuotesOfAsync(SeededUsers.BoreasName)).Count;

        var response = await sales.PostAsync("/api/quotes", Json(bodyTemplate.Replace("{C}", customerId.ToString(), StringComparison.Ordinal)), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, caseName);
        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        var errors = await response.FieldErrorsAsync();
        errors.Keys.ToList().ShouldBe([property]);
        errors[property].ShouldBe([message]);
        (await factory.QuotesOfAsync(SeededUsers.BoreasName)).Count.ShouldBe(before, "a refused quote is not stored");
    }

    [Fact]
    public async Task AC2_ManyInvalidFields_AreAllReportedTogether()
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);

        var response = await sales.PostAsync("/api/quotes", Json("""{"amount":-1}"""), Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        (await response.FieldErrorsAsync()).Keys.ShouldBe(["CustomerId", "Title", "Amount", "ValidUntil"], ignoreOrder: true);
    }

    [Fact]
    public async Task AC2_BoundaryAmounts_AreAccepted()
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);

        foreach (var amount in new[] { 0.01m, 999_999_999.99m, 12_500m })
        {
            var response = await sales.PostQuoteAsync(factory, customerId, "Sınır", amount);
            response.StatusCode.ShouldBe(HttpStatusCode.Created, amount.ToString(System.Globalization.CultureInfo.InvariantCulture));
            (await response.ReadJsonAsync()).GetProperty("amount").GetDecimal().ShouldBe(amount);
        }
    }

    [Fact]
    public async Task AC2_ValidityToday_IsAccepted()
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);

        var response = await sales.PostAsJsonAsync(
            "/api/quotes", new { customerId, title = "Bugün geçerli", amount = 10m, validUntil = factory.LocalDatePlus(0) }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task AC2_MalformedJson_KeepsThePlain400()
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);

        var response = await sales.PostAsync("/api/quotes", Json("{ not json"), Ct);

        await response.ShouldBePlainBadRequestAsync();
    }

    [Fact]
    public async Task AC2_UnknownCustomer_Is404NotAFieldError()
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);

        var response = await sales.PostQuoteAsync(factory, Guid.NewGuid());

        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound);
    }

    private static StringContent Json(string body) => new(body, System.Text.Encoding.UTF8, "application/json");
}
