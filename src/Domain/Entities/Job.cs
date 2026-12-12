using CompanyScorecard.Domain.Common;

namespace CompanyScorecard.Domain.Entities;

/// <summary>
/// The work won with a quote (spec 0009). Created only by <see cref="FromWonQuote"/> — in the close command and in the
/// demo-data seeders — and never edited by hand: contract amount, customer and title are the quote's.
/// Stable names for spec 0010 (expenses link to it): table <c>jobs</c>, columns <c>id</c>, <c>organization_id</c>,
/// <c>number</c>, <c>title</c>, <c>customer_id</c>, <c>responsible_user_id</c>, <c>quote_id</c>, <c>contract_amount</c>.
/// </summary>
public class Job : Entity, ITenantOwned
{
    public const int DefaultPaymentTermDays = 30;

    public Guid OrganizationId { get; set; }

    /// <summary><c>IS-NNN</c> (stored ASCII, the UI shows İŞ-NNN), unique per organization, never reused.</summary>
    public string Number { get; set; } = string.Empty;

    public Guid QuoteId { get; set; }

    public Guid CustomerId { get; set; }

    public Guid ResponsibleUserId { get; set; }

    public string Title { get; set; } = string.Empty;

    /// <summary>The quote's contract amount (the current revision's amount at the close).</summary>
    public decimal ContractAmount { get; set; }

    /// <summary>Copied onto each invoice when it is recorded; changing it never moves an existing due date.</summary>
    public int PaymentTermDays { get; set; } = DefaultPaymentTermDays;

    /// <summary>Moves with every plan, invoice, collection or term change; orders the list.</summary>
    public DateTimeOffset LastChangedAt { get; set; }

    /// <summary>Optimistic-concurrency token (PostgreSQL <c>xmin</c>); every write carries the version it read.</summary>
    public uint Version { get; set; }

    /// <summary><c>IS-NNN</c>: at least three digits, more when the organization has won a thousand quotes.</summary>
    public static string FormatNumber(int sequence) => "IS-" + sequence.ToString("000", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The one conversion of a won quote into its job: no plan, 30-day term, the quote's responsible.</summary>
    public static Job FromWonQuote(Quote quote, string number, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(quote);
        return new Job
        {
            Id = Guid.CreateVersion7(now),
            OrganizationId = quote.OrganizationId,
            Number = number,
            QuoteId = quote.Id,
            CustomerId = quote.CustomerId,
            ResponsibleUserId = quote.ResponsibleUserId,
            Title = quote.Title,
            ContractAmount = quote.ContractAmount ?? quote.Amount,
            PaymentTermDays = DefaultPaymentTermDays,
            LastChangedAt = now,
        };
    }
}
