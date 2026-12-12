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
/// Spec 0009 demo data, per organization: every WON quote without a job gets one through <see cref="Job.FromWonQuote"/> and
/// the job number allocator (in closing order, like the migration's backfill); WON quotes are added until six exist; then six
/// jobs, in number order, get the scenarios the İşler ve Gelir list shows — no plan, planned only, invoiced and not collected,
/// partly collected and overdue, fully collected (TAMAMLANDI), and two invoices (one overdue and uncollected, one partly
/// collected and not overdue). Dates are relative to today in the organization's zone. A job that already has a plan item or
/// any fact is left as it is. Only rows are added: no account, no secret, nothing existing is changed.
/// </summary>
public sealed class RevenueV1DemoTopUp : IDemoDataTopUp
{
    public const string MarkerKey = "revenue-v1";

    /// <summary>The jobs the list should show at least (requirement 19).</summary>
    public const int MinimumWonQuotes = 6;

    private static readonly (string Title, decimal Amount)[] _wonCatalog =
    [
        ("Paketleme hattı yenileme", 268000m),
        ("Kontrol odası otomasyonu", 142500m),
        ("Depo yönetim yazılımı", 187000m),
        ("Enerji verimliliği etüdü", 54000m),
        ("Pompa istasyonu revizyonu", 331500m),
        ("Üretim izleme panosu", 96800m),
    ];

    public string Key => MarkerKey;

    public async Task ApplyAsync(ScorecardDbContext context, DemoOrganization organization, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(organization.Organization.TimeZone);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        var organizationId = organization.Organization.Id;

        await AddMissingWonQuotesAsync(context, organization, now, zone, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        await AddMissingJobsAsync(context, organization, now, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        // T-2 — written reason: no signed-in user at start-up, so the tenant filter would hide every row. Every read below is
        // scoped to the one organization being topped up, and every row written carries its id.
        var jobs = (await context.Jobs.IgnoreQueryFilters().Where(j => j.OrganizationId == organizationId).ToListAsync(cancellationToken))
            .OrderBy(j => j.Number.Length).ThenBy(j => j.Number, StringComparer.Ordinal)
            .ToList();
        var touched = (await context.PlanItems.IgnoreQueryFilters().Where(p => p.OrganizationId == organizationId).Select(p => p.JobId).ToListAsync(cancellationToken))
            .Concat(await context.Invoices.IgnoreQueryFilters().Where(i => i.OrganizationId == organizationId).Select(i => i.JobId).ToListAsync(cancellationToken))
            .Concat(await context.Collections.IgnoreQueryFilters().Where(c => c.OrganizationId == organizationId).Select(c => c.JobId).ToListAsync(cancellationToken))
            .ToHashSet();

        var writer = new ScenarioWriter(context, organization, now, today, zone);
        var scenarios = new Action<ScenarioWriter, Job>[]
        {
            static (_, _) => { }, // no plan
            static (w, j) => w.PlannedOnly(j),
            static (w, j) => w.InvoicedNotCollected(j),
            static (w, j) => w.PartlyCollectedAndOverdue(j),
            static (w, j) => w.FullyCollected(j),
            static (w, j) => w.TwoInvoices(j),
        };

        var candidates = jobs.Where(j => !touched.Contains(j.Id)).Take(scenarios.Length).ToList();
        for (var index = 0; index < candidates.Count; index++)
        {
            scenarios[index](writer, candidates[index]);
        }
    }

    private static async Task AddMissingWonQuotesAsync(ScorecardDbContext context, DemoOrganization organization, DateTimeOffset now, TimeZoneInfo zone, CancellationToken cancellationToken)
    {
        var organizationId = organization.Organization.Id;

        // T-2 — written reason: see ApplyAsync; one organization, by id.
        var won = await context.Quotes.IgnoreQueryFilters().CountAsync(q => q.OrganizationId == organizationId && q.Status == QuoteStatus.Won, cancellationToken);
        for (var index = 0; won + index < MinimumWonQuotes; index++)
        {
            var (title, amount) = _wonCatalog[index % _wonCatalog.Length];
            var responsible = index % 2 == 0 ? organization.Owner : organization.Sales;
            var customer = organization.Customers[index % organization.Customers.Count];
            var closedAt = now.AddDays(-(9 + (index * 11)));
            var sentAt = closedAt.AddDays(-14);
            var createdAt = sentAt.AddDays(-2);
            var year = TimeZoneInfo.ConvertTime(createdAt, zone).Year;
            var sequence = await QuoteNumberAllocator.NextAsync(context, organizationId, year, cancellationToken);
            var number = string.Create(CultureInfo.InvariantCulture, $"TKF-{year}-{sequence:000}");
            var validUntil = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(sentAt, zone).DateTime).AddDays(30);
            const string scope = "Demo verisi (İşler ve Gelir)";

            var quote = new Quote
            {
                Id = Guid.CreateVersion7(createdAt),
                OrganizationId = organizationId,
                Number = number,
                Year = year,
                CustomerId = customer.Id,
                ResponsibleUserId = responsible.Id,
                Title = title,
                Status = QuoteStatus.Won,
                Amount = amount,
                ContractAmount = amount,
                ValidUntil = validUntil,
                ScopeNote = scope,
                CurrentRevision = 0,
                SentAt = sentAt,
                ClosedAt = closedAt,
                ClosedByUserId = organization.Owner.Id,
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
                ScopeNote = scope,
                CreatedByUserId = responsible.Id,
                CreatedAt = createdAt,
            });
            AddQuoteEvent(context, quote, QuoteEventType.Created, QuoteEventDetails.Created(number), responsible, createdAt);
            AddQuoteEvent(context, quote, QuoteEventType.Sent, QuoteEventDetails.Sent(number), responsible, sentAt);
            AddQuoteEvent(context, quote, QuoteEventType.Won, QuoteEventDetails.Won(number), organization.Owner, closedAt);
        }
    }

    private static async Task AddMissingJobsAsync(ScorecardDbContext context, DemoOrganization organization, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var organizationId = organization.Organization.Id;

        // T-2 — written reason: see ApplyAsync; one organization, by id.
        var withJob = await context.Jobs.IgnoreQueryFilters().Where(j => j.OrganizationId == organizationId).Select(j => j.QuoteId).ToListAsync(cancellationToken);
        var missing = (await context.Quotes.IgnoreQueryFilters().Where(q => q.OrganizationId == organizationId && q.Status == QuoteStatus.Won).ToListAsync(cancellationToken))
            .Where(q => !withJob.Contains(q.Id))
            .OrderBy(q => q.ClosedAt ?? now).ThenBy(q => q.Number, StringComparer.Ordinal);

        foreach (var quote in missing)
        {
            var closedAt = quote.ClosedAt ?? now;
            var sequence = await JobNumberAllocator.NextAsync(context, organizationId, cancellationToken);
            var job = Job.FromWonQuote(quote, Job.FormatNumber(sequence), closedAt);
            job.CreatedAt = closedAt;
            context.Jobs.Add(job);
            context.EventLogs.Add(new EventLog
            {
                Id = Guid.CreateVersion7(closedAt),
                OrganizationId = organizationId,
                EntityType = JobEventWriter.EntityType,
                EntityId = job.Id,
                Event = JobEventType.JobCreated.ToString(),
                ActorUserId = organization.Owner.Id,
                Detail = JobEventDetails.Created(job.Number, quote.Number, job.ContractAmount),
                CreatedAt = closedAt,
            });
        }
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

    /// <summary>Writes plan items, invoices and collections the way the commands do, with their events; dates are days before today.</summary>
    private sealed class ScenarioWriter(ScorecardDbContext context, DemoOrganization organization, DateTimeOffset now, DateOnly today, TimeZoneInfo zone)
    {
        private int _changed;

        public void PlannedOnly(Job job)
        {
            Plan(job, (30, "Peşinat", PlanItemType.Installment, 10), (40, "Ara ödeme", PlanItemType.ProgressPayment, 40), (30, "Bakiye", PlanItemType.Installment, 75));
        }

        public void InvoicedNotCollected(Job job)
        {
            var items = Plan(job, (50, "Peşinat", PlanItemType.Installment, -5), (50, "Bakiye", PlanItemType.Installment, 30));
            Invoice(job, items[0], "A", today.AddDays(-3));
        }

        public void PartlyCollectedAndOverdue(Job job)
        {
            var items = Plan(job, (50, "Hakediş 1", PlanItemType.ProgressPayment, -55), (50, "Hakediş 2", PlanItemType.ProgressPayment, 40));
            var invoice = Invoice(job, items[0], "A", today.AddDays(-50)); // due 20 days ago
            Collect(job, items[0], invoice, today.AddDays(-35), Math.Round(invoice.Amount * 0.4m, 2, MidpointRounding.AwayFromZero), "Havale, 1. kısım");
        }

        public void FullyCollected(Job job)
        {
            var items = Plan(job, (50, "Peşinat", PlanItemType.Installment, -70), (50, "Bakiye", PlanItemType.Installment, -30));
            var first = Invoice(job, items[0], "A", today.AddDays(-65));
            Collect(job, items[0], first, today.AddDays(-50), first.Amount, "Havale");
            var second = Invoice(job, items[1], "B", today.AddDays(-28));
            var part = Math.Round(second.Amount * 0.6m, 2, MidpointRounding.AwayFromZero);
            Collect(job, items[1], second, today.AddDays(-10), part, "Havale, 1. kısım");
            Collect(job, items[1], second, today.AddDays(-4), second.Amount - part, "Havale, 2. kısım");
        }

        public void TwoInvoices(Job job)
        {
            var items = Plan(job, (40, "Taksit 1", PlanItemType.Installment, -65), (40, "Taksit 2", PlanItemType.Installment, -12), (20, "Taksit 3", PlanItemType.Installment, 45));
            Invoice(job, items[0], "A", today.AddDays(-60)); // overdue, nothing collected
            var second = Invoice(job, items[1], "B", today.AddDays(-9)); // not yet due
            Collect(job, items[1], second, today.AddDays(-2), Math.Round(second.Amount * 0.5m, 2, MidpointRounding.AwayFromZero), "Havale, 1. kısım");
        }

        /// <summary>Items as percentages of the contract (the last takes the remainder, so the plan equals the contract to the kuruş).</summary>
        private List<PlanItem> Plan(Job job, params (int Percent, string Name, PlanItemType Type, int DaysFromToday)[] spec)
        {
            var items = new List<PlanItem>(spec.Length);
            var allocated = 0m;
            for (var position = 0; position < spec.Length; position++)
            {
                var (percent, name, type, days) = spec[position];
                var amount = position == spec.Length - 1
                    ? job.ContractAmount - allocated
                    : Math.Round(job.ContractAmount * percent / 100m, 2, MidpointRounding.AwayFromZero);
                allocated += amount;
                var item = new PlanItem
                {
                    Id = Guid.CreateVersion7(now),
                    OrganizationId = job.OrganizationId,
                    JobId = job.Id,
                    Position = position,
                    Name = name,
                    Type = type,
                    ExpectedDate = today.AddDays(days),
                    Amount = amount,
                };
                items.Add(item);
                context.PlanItems.Add(item);
            }

            var planDate = today.AddDays(Math.Min(0, spec.Min(s => s.DaysFromToday)) - 5);
            AddEvent(job, JobEventType.PlanSaved, JobEventDetails.PlanSaved(job.Number, items.Count, job.ContractAmount), planDate);
            Touch(job, planDate);
            return items;
        }

        private Invoice Invoice(Job job, PlanItem item, string suffix, DateOnly date)
        {
            var number = string.Create(CultureInfo.InvariantCulture, $"FT-DEMO-{job.Number[3..]}-{suffix}");
            var invoice = new Invoice
            {
                Id = Guid.CreateVersion7(now),
                OrganizationId = job.OrganizationId,
                JobId = job.Id,
                PlanItemId = item.Id,
                Number = number,
                InvoiceDate = date,
                Amount = item.Amount,
                PaymentTermDays = job.PaymentTermDays,
                DueDate = Overdue.DueDate(date, job.PaymentTermDays),
                CreatedByUserId = organization.Owner.Id,
                CreatedAt = At(date),
            };
            context.Invoices.Add(invoice);
            AddEvent(job, JobEventType.InvoiceRecorded, JobEventDetails.InvoiceRecorded(job.Number, item.Name, number, item.Amount), date);
            Touch(job, date);
            return invoice;
        }

        private void Collect(Job job, PlanItem item, Invoice invoice, DateOnly date, decimal amount, string note)
        {
            context.Collections.Add(new Collection
            {
                Id = Guid.CreateVersion7(now),
                OrganizationId = job.OrganizationId,
                JobId = job.Id,
                InvoiceId = invoice.Id,
                CollectionDate = date,
                Amount = amount,
                Note = note,
                CreatedByUserId = organization.Owner.Id,
                CreatedAt = At(date),
            });
            AddEvent(job, JobEventType.CollectionRecorded, JobEventDetails.CollectionRecorded(job.Number, item.Name, invoice.Number, amount, date), date);
            Touch(job, date);
        }

        private void AddEvent(Job job, JobEventType type, string detail, DateOnly date)
        {
            var at = At(date);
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
        }

        /// <summary>The job moves with its latest change, so the list's "last changed first" order follows the demo history.</summary>
        private void Touch(Job job, DateOnly date)
        {
            var at = At(date).AddMinutes(_changed++);
            if (at > job.LastChangedAt)
            {
                job.LastChangedAt = at > now ? now : at;
            }
        }

        /// <summary>Local noon of <paramref name="date"/> as an instant, never after now.</summary>
        private DateTimeOffset At(DateOnly date)
        {
            var local = DateTime.SpecifyKind(date.ToDateTime(new TimeOnly(12, 0)), DateTimeKind.Unspecified);
            var instant = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zone), TimeSpan.Zero);
            return instant > now ? now : instant;
        }
    }
}
