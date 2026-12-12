using CompanyScorecard.Application.Features.Jobs;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Persistence.Seeding.DemoTopUps;

/// <summary>
/// Spec 0015 demo data (requirement 14), per organization: on the first days of a quarter or year the existing demo collections
/// (2–35 days old) fall in the previous period, so Bu çeyrek and Bu yıl would show ₺0 Tahsil edilen. It tops up only what is missing:
/// when no Ödendi expense is dated in the current quarter it adds one paid general expense dated the seed day, and when no active
/// collection is dated in the current quarter it adds one partial collection (10% of the remainder) dated the seed day on an open,
/// not-yet-due invoice (one that already has a collection, else the one with the latest due date), so the overdue figure is untouched.
/// A quarter contains its year's part up to today, so the year is covered too (plan 0015, A-1). The collection is written the way the command does (its
/// <c>CollectionRecorded</c> event and the job's <c>LastChangedAt</c>, T-16). The key sorts after both dependencies
/// (<c>revenue-v1</c>, <c>revenue-v1-expenses</c>; ordinal order, T-18). Only rows are added; no existing fact (amount, date, status) changes.
/// </summary>
public sealed class KarneV2DemoTopUp : IDemoDataTopUp
{
    public const string MarkerKey = "revenue-v1-expenses-karne-v2";

    public string Key => MarkerKey;

    public async Task ApplyAsync(ScorecardDbContext context, DemoOrganization organization, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var organizationId = organization.Organization.Id;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(organization.Organization.TimeZone);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);

        // T-2 — written reason: no signed-in user at start-up, so the tenant filter would hide every row. Every read is scoped
        // to the one organization being topped up, and every row written carries its id.
        var quarterStart = new DateOnly(today.Year, ((today.Month - 1) / 3 * 3) + 1, 1);
        var category = (await context.ExpenseCategories.IgnoreQueryFilters().Where(c => c.OrganizationId == organizationId).ToListAsync(cancellationToken))
            .OrderBy(c => c.Name, StringComparer.Ordinal)
            .FirstOrDefault();
        var hasPaidInQuarter = await context.Expenses.IgnoreQueryFilters()
            .AnyAsync(e => e.OrganizationId == organizationId && e.PaymentStatus == PaymentStatus.Paid && e.PaidOn >= quarterStart && e.PaidOn <= today, cancellationToken);
        if (category is not null && !hasPaidInQuarter)
        {
            context.Expenses.Add(new Expense
            {
                Id = Guid.CreateVersion7(now),
                OrganizationId = organizationId,
                ExpenseDate = today,
                Amount = 1850m,
                CategoryId = category.Id,
                Supplier = "Demo gideri (Karne)",
                PaymentStatus = PaymentStatus.Paid,
                PaidOn = today,
                CreatedByUserId = organization.Owner.Id,
                CreatedAt = now,
            });
        }

        var hasCollectionInQuarter = await context.Collections.IgnoreQueryFilters()
            .AnyAsync(c => c.OrganizationId == organizationId && c.CancelledAt == null && c.CollectionDate >= quarterStart && c.CollectionDate <= today, cancellationToken);
        if (hasCollectionInQuarter)
        {
            return;
        }

        var open = (await context.Invoices.IgnoreQueryFilters()
                .Where(i => i.OrganizationId == organizationId && i.CancelledAt == null && i.DueDate >= today)
                .Select(i => new
                {
                    Invoice = i,
                    Paid = context.Collections.IgnoreQueryFilters().Where(c => c.InvoiceId == i.Id && c.CancelledAt == null).Sum(c => (decimal?)c.Amount) ?? 0m,
                })
                .ToListAsync(cancellationToken))
            .Where(row => row.Invoice.Amount > row.Paid)
            .OrderByDescending(row => row.Paid > 0m).ThenByDescending(row => row.Invoice.DueDate).ThenBy(row => row.Invoice.Number, StringComparer.Ordinal)
            .FirstOrDefault();
        if (open is null)
        {
            return;
        }

        var invoice = open.Invoice;
        var amount = Math.Round((invoice.Amount - open.Paid) * 0.10m, 2, MidpointRounding.AwayFromZero);
        if (amount <= 0m)
        {
            return;
        }

        var job = await context.Jobs.IgnoreQueryFilters().SingleAsync(j => j.OrganizationId == organizationId && j.Id == invoice.JobId, cancellationToken);
        var item = await context.PlanItems.IgnoreQueryFilters().SingleAsync(p => p.OrganizationId == organizationId && p.Id == invoice.PlanItemId, cancellationToken);
        var local = DateTime.SpecifyKind(today.ToDateTime(new TimeOnly(12, 0)), DateTimeKind.Unspecified);
        var at = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zone), TimeSpan.Zero);
        if (at > now)
        {
            at = now;
        }

        context.Collections.Add(new Collection
        {
            Id = Guid.CreateVersion7(now),
            OrganizationId = organizationId,
            JobId = job.Id,
            InvoiceId = invoice.Id,
            CollectionDate = today,
            Amount = amount,
            Note = "Havale, kısmi (Karne demosu)",
            CreatedByUserId = organization.Owner.Id,
            CreatedAt = at,
        });
        context.EventLogs.Add(new EventLog
        {
            Id = Guid.CreateVersion7(at),
            OrganizationId = organizationId,
            EntityType = JobEventWriter.EntityType,
            EntityId = job.Id,
            Event = JobEventType.CollectionRecorded.ToString(),
            ActorUserId = organization.Owner.Id,
            Detail = JobEventDetails.CollectionRecorded(job.Number, item.Name, invoice.Number, amount, today),
            CreatedAt = at,
        });
        if (at > job.LastChangedAt)
        {
            job.LastChangedAt = at;
        }
    }
}
