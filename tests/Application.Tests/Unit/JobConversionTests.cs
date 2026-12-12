using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-1 at the domain level: the one conversion of a won quote into its job.</summary>
[Trait("Category", "Unit")]
public class JobConversionTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void AC1_FromWonQuote_CopiesFields()
    {
        var quote = new Quote
        {
            Id = Guid.NewGuid(),
            OrganizationId = Guid.NewGuid(),
            Number = "TKF-2026-007",
            CustomerId = Guid.NewGuid(),
            ResponsibleUserId = Guid.NewGuid(),
            Title = "Fabrika otomasyonu",
            Status = QuoteStatus.Won,
            Amount = 395000m,
            ContractAmount = 395000m,
        };

        var job = Job.FromWonQuote(quote, "IS-008", _now);

        job.Id.ShouldNotBe(Guid.Empty);
        job.OrganizationId.ShouldBe(quote.OrganizationId);
        job.Number.ShouldBe("IS-008");
        job.QuoteId.ShouldBe(quote.Id);
        job.CustomerId.ShouldBe(quote.CustomerId);
        job.ResponsibleUserId.ShouldBe(quote.ResponsibleUserId);
        job.Title.ShouldBe("Fabrika otomasyonu");
        job.ContractAmount.ShouldBe(395000m);
        job.PaymentTermDays.ShouldBe(30);
        job.LastChangedAt.ShouldBe(_now);
    }

    [Theory]
    [InlineData(1, "IS-001")]
    [InlineData(42, "IS-042")]
    [InlineData(999, "IS-999")]
    [InlineData(1000, "IS-1000")]
    public void FormatNumber_HasAtLeastThreeDigits(int sequence, string expected) =>
        Job.FormatNumber(sequence).ShouldBe(expected);
}
