using System.Globalization;
using CompanyScorecard.Application.Features.Jobs;
using CompanyScorecard.Application.Features.Quotes;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Domain.Rules;
using CompanyScorecard.Persistence.Contexts;
using CompanyScorecard.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Persistence.Seeding.DemoTopUps;

/// <summary>
/// Spec 0016 demo data, plan amendment A-5 (VERIFY V1-6), per organization: the earlier demo collections all fall in the last weeks,
/// so the Hedefler page showed ₺0 for the previous year ("Geçen yıl") and for the current year's months before the current quarter.
/// Every month from January of the previous year up to the month before the current quarter that has no active collection gets one:
/// a single long-running job (a yearly service contract won on 20.12 two years back, with its quote, revision and events, numbered by
/// the allocators) gets one plan item per such month, invoiced on the 5th and fully collected on the 20th (before the 30-day due date,
/// so the overdue figures do not move), plus a "Bakiye" item due in the future that stays uninvoiced (so the job stays open and the
/// closed-jobs count does not move). The current quarter is left to the earlier top-ups. Nothing is dated after today; nothing existing
/// changes. Written the way the commands write (events, the job's <c>LastChangedAt</c>, T-16). The key sorts after <c>targets-v1</c> (T-18).
/// </summary>
public sealed class TargetsCollectionsDemoTopUp : IDemoDataTopUp
{
    public const string MarkerKey = "targets-v1-collections";

    /// <summary>The scope note of the demo quote, so tests can tell it from the other top-ups' quotes.</summary>
    public const string ScopeNote = "Demo verisi (Hedefler, geçmiş tahsilatlar)";

    private const string Title = "Yıllık işletme ve bakım sözleşmesi";

    /// <summary>The uninvoiced last item that keeps the job open.</summary>
    private const decimal Remainder = 120000m;

    /// <summary>Oca–Ara collections of the previous year (mockup 0016, A25).</summary>
    private static readonly decimal[] _previousYear = [120000, 140000, 160000, 150000, 170000, 160000, 150000, 90000, 200000, 210000, 230000, 260000];

    /// <summary>Oca–Eyl collections of the current year (mockup 0016, A26); a later month is always in the current quarter.</summary>
    private static readonly decimal[] _currentYear = [150000, 170000, 210000, 190000, 240000, 200000, 180000, 120000, 270000];

    public string Key => MarkerKey;

    public async Task ApplyAsync(ScorecardDbContext context, DemoOrganization organization, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var organizationId = organization.Organization.Id;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(organization.Organization.TimeZone);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        var quarterStart = new DateOnly(today.Year, ((today.Month - 1) / 3 * 3) + 1, 1);
        var from = new DateOnly(today.Year - 1, 1, 1);

        // T-2 — written reason: no signed-in user at start-up, so the tenant filter would hide every row. Every read is scoped to the
        // one organization being topped up, and every row written carries its id.
        var collected = (await context.Collections.IgnoreQueryFilters()
                .Where(c => c.OrganizationId == organizationId && c.CancelledAt == null && c.CollectionDate >= from && c.CollectionDate < quarterStart)
                .Select(c => c.CollectionDate)
                .ToListAsync(cancellationToken))
            .Select(d => new DateOnly(d.Year, d.Month, 1))
            .ToHashSet();
        var months = new List<DateOnly>();
        for (var month = from; month < quarterStart; month = month.AddMonths(1))
        {
            if (!collected.Contains(month))
            {
                months.Add(month);
            }
        }

        if (months.Count == 0)
        {
            return;
        }

        var amounts = months.Select(m => (m.Year == today.Year ? _currentYear : _previousYear)[m.Month - 1]).ToList();
        var contract = amounts.Sum() + Remainder;
        var quote = await AddWonQuoteAsync(context, organization, contract, LocalNoon(new DateOnly(today.Year - 2, 12, 20), zone), zone, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        var closedAt = quote.ClosedAt!.Value;
        var sequence = await JobNumberAllocator.NextAsync(context, organizationId, cancellationToken);
        var job = Job.FromWonQuote(quote, Job.FormatNumber(sequence), closedAt);
        job.CreatedAt = closedAt;
        context.Jobs.Add(job);
        AddJobEvent(context, organization, job, JobEventType.JobCreated, JobEventDetails.Created(job.Number, quote.Number, job.ContractAmount), closedAt);

        var items = new List<PlanItem>(months.Count + 1);
        for (var index = 0; index <= months.Count; index++)
        {
            var last = index == months.Count;
            var item = new PlanItem
            {
                Id = Guid.CreateVersion7(now),
                OrganizationId = organizationId,
                JobId = job.Id,
                Position = index,
                Name = last ? "Bakiye" : string.Create(CultureInfo.InvariantCulture, $"{months[index]:yyyy-MM} hizmet bedeli"),
                Type = PlanItemType.Installment,
                ExpectedDate = last ? today.AddDays(45) : months[index].AddDays(4),
                Amount = last ? Remainder : amounts[index],
            };
            items.Add(item);
            context.PlanItems.Add(item);
        }

        var planAt = closedAt.AddDays(3);
        AddJobEvent(context, organization, job, JobEventType.PlanSaved, JobEventDetails.PlanSaved(job.Number, items.Count, contract), planAt);
        var lastChanged = planAt;

        for (var index = 0; index < months.Count; index++)
        {
            var item = items[index];
            var invoiceDate = months[index].AddDays(4);
            var collectionDate = months[index].AddDays(19);
            var invoiceNumber = string.Create(CultureInfo.InvariantCulture, $"FT-DEMO-{job.Number[3..]}-{months[index]:yyyyMM}");
            var invoice = new Invoice
            {
                Id = Guid.CreateVersion7(now),
                OrganizationId = organizationId,
                JobId = job.Id,
                PlanItemId = item.Id,
                Number = invoiceNumber,
                InvoiceDate = invoiceDate,
                Amount = item.Amount,
                PaymentTermDays = job.PaymentTermDays,
                DueDate = Overdue.DueDate(invoiceDate, job.PaymentTermDays),
                CreatedByUserId = organization.Owner.Id,
                CreatedAt = LocalNoon(invoiceDate, zone),
            };
            context.Invoices.Add(invoice);
            AddJobEvent(context, organization, job, JobEventType.InvoiceRecorded, JobEventDetails.InvoiceRecorded(job.Number, item.Name, invoiceNumber, item.Amount), invoice.CreatedAt);

            var collectedAt = LocalNoon(collectionDate, zone);
            context.Collections.Add(new Collection
            {
                Id = Guid.CreateVersion7(collectedAt),
                OrganizationId = organizationId,
                JobId = job.Id,
                InvoiceId = invoice.Id,
                CollectionDate = collectionDate,
                Amount = item.Amount,
                Note = "Havale",
                CreatedByUserId = organization.Owner.Id,
                CreatedAt = collectedAt,
            });
            AddJobEvent(context, organization, job, JobEventType.CollectionRecorded, JobEventDetails.CollectionRecorded(job.Number, item.Name, invoiceNumber, item.Amount, collectionDate), collectedAt);
            lastChanged = collectedAt;
        }

        job.LastChangedAt = lastChanged > now ? now : lastChanged;
    }

    private static async Task<Quote> AddWonQuoteAsync(ScorecardDbContext context, DemoOrganization organization, decimal amount, DateTimeOffset closedAt, TimeZoneInfo zone, CancellationToken cancellationToken)
    {
        var organizationId = organization.Organization.Id;
        var sentAt = closedAt.AddDays(-14);
        var createdAt = sentAt.AddDays(-2);
        var year = TimeZoneInfo.ConvertTime(createdAt, zone).Year;
        var sequence = await QuoteNumberAllocator.NextAsync(context, organizationId, year, cancellationToken);
        var number = string.Create(CultureInfo.InvariantCulture, $"TKF-{year}-{sequence:000}");
        var validUntil = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(sentAt, zone).DateTime).AddDays(30);
        var owner = organization.Owner;

        var quote = new Quote
        {
            Id = Guid.CreateVersion7(createdAt),
            OrganizationId = organizationId,
            Number = number,
            Year = year,
            CustomerId = organization.Customers[0].Id,
            ResponsibleUserId = owner.Id,
            Title = Title,
            Status = QuoteStatus.Won,
            Amount = amount,
            ContractAmount = amount,
            ValidUntil = validUntil,
            ScopeNote = ScopeNote,
            CurrentRevision = 0,
            SentAt = sentAt,
            ClosedAt = closedAt,
            ClosedByUserId = owner.Id,
            CreatedAt = createdAt,
            LastChangedAt = closedAt,
        };
        context.Quotes.Add(quote);
        context.QuoteRevisions.Add(new QuoteRevision
        {
            Id = Guid.CreateVersion7(createdAt),
            OrganizationId = organizationId,
            QuoteId = quote.Id,
            Number = 0,
            Amount = amount,
            ValidUntil = validUntil,
            ScopeNote = ScopeNote,
            CreatedByUserId = owner.Id,
            CreatedAt = createdAt,
        });
        AddQuoteEvent(context, quote, QuoteEventType.Created, QuoteEventDetails.Created(number), owner, createdAt);
        AddQuoteEvent(context, quote, QuoteEventType.Sent, QuoteEventDetails.Sent(number), owner, sentAt);
        AddQuoteEvent(context, quote, QuoteEventType.Won, QuoteEventDetails.Won(number), owner, closedAt);
        return quote;
    }

    private static void AddQuoteEvent(ScorecardDbContext context, Quote quote, QuoteEventType type, string detail, User actor, DateTimeOffset at) =>
        context.EventLogs.Add(new EventLog
        {
            Id = Guid.CreateVersion7(at),
            OrganizationId = quote.OrganizationId,
            EntityType = QuoteEventWriter.EntityType,
            EntityId = quote.Id,
            Event = type.ToString(),
            ActorUserId = actor.Id,
            Detail = detail,
            CreatedAt = at,
        });

    private static void AddJobEvent(ScorecardDbContext context, DemoOrganization organization, Job job, JobEventType type, string detail, DateTimeOffset at) =>
        context.EventLogs.Add(new EventLog
        {
            Id = Guid.CreateVersion7(at),
            OrganizationId = job.OrganizationId,
            EntityType = JobEventWriter.EntityType,
            EntityId = job.Id,
            Event = type.ToString(),
            ActorUserId = organization.Owner.Id,
            Detail = detail,
            CreatedAt = at,
        });

    private static DateTimeOffset LocalNoon(DateOnly day, TimeZoneInfo zone)
    {
        var local = DateTime.SpecifyKind(day.ToDateTime(new TimeOnly(12, 0)), DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zone), TimeSpan.Zero);
    }
}
