using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Persistence.Seeding.DemoTopUps;

/// <summary>
/// Spec 0010 demo data, per organization: about six months of expenses over every default category, some still to be paid and
/// some overdue; expenses are linked to the organization's jobs when jobs exist. The key sorts after revenue-v1 (ordinal; the runner
/// orders top-ups by key), so on a brand-new database the jobs of revenue-v1 exist when this one runs. Dates are relative to today in the
/// organization's zone. Only rows are added; the marker written by the runner makes a second run add nothing.
/// </summary>
public sealed class ExpensesV1DemoTopUp : IDemoDataTopUp
{
    public const string MarkerKey = "revenue-v1-expenses";

    private static readonly (string Category, decimal Amount, string Supplier)[] _monthly =
    [
        ("Kira", 48500m, "Merkez Gayrimenkul"),
        ("Personel", 186250.50m, "Maaş ve SGK"),
        ("Malzeme", 22340.75m, "Anka Elektrik"),
        ("Ulaşım", 3180m, "Hızlı Nakliyat"),
        ("Taşeron", 41200m, "Yıldız Montaj"),
    ];

    public string Key => MarkerKey;

    public async Task ApplyAsync(ScorecardDbContext context, DemoOrganization organization, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var organizationId = organization.Organization.Id;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(organization.Organization.TimeZone);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);

        // T-2 — written reason: no signed-in user at start-up, so the tenant filter would hide every row. Every read is scoped
        // to the one organization being topped up, and every row written carries its id.
        var categories = await context.ExpenseCategories.IgnoreQueryFilters().Where(c => c.OrganizationId == organizationId).ToListAsync(cancellationToken);
        if (categories.Count == 0 || await context.Expenses.IgnoreQueryFilters().AnyAsync(e => e.OrganizationId == organizationId, cancellationToken))
        {
            return;
        }

        var jobs = (await context.Jobs.IgnoreQueryFilters().Where(j => j.OrganizationId == organizationId).ToListAsync(cancellationToken))
            .OrderBy(j => j.Number.Length).ThenBy(j => j.Number, StringComparer.Ordinal)
            .ToList();

        var byName = categories.ToDictionary(c => c.Name, StringComparer.Ordinal);
        var fallback = categories.OrderBy(c => c.Name, StringComparer.Ordinal).First();
        var counter = 0;

        for (var monthsAgo = 5; monthsAgo >= 0; monthsAgo--)
        {
            var first = new DateOnly(today.Year, today.Month, 1).AddMonths(-monthsAgo);
            foreach (var (name, amount, supplier) in _monthly)
            {
                var category = byName.GetValueOrDefault(name, fallback);
                var date = first.AddDays(Math.Min(counter % 20 + 1, DateTime.DaysInMonth(first.Year, first.Month) - 1));
                if (date > today)
                {
                    date = today;
                }

                // Older months are paid; in the current and previous month every third one is still to be paid (some already overdue).
                var toPay = monthsAgo <= 1 && counter % 3 == 0;
                var due = toPay ? (monthsAgo == 0 ? today.AddDays(10 + counter % 5) : today.AddDays(-(3 + counter % 6))) : (DateOnly?)null;
                var job = name is "Malzeme" or "Taşeron" && jobs.Count > 0 ? jobs[counter % jobs.Count] : null;

                context.Expenses.Add(new Expense
                {
                    Id = Guid.CreateVersion7(now.AddMilliseconds(counter)),
                    OrganizationId = organizationId,
                    ExpenseDate = date,
                    Amount = amount + (counter % 7 * 10),
                    CategoryId = category.Id,
                    Supplier = supplier,
                    Note = null,
                    JobId = job?.Id,
                    PaymentStatus = toPay ? PaymentStatus.ToPay : PaymentStatus.Paid,
                    PaidOn = toPay ? null : date,
                    DueOn = due,
                    CreatedByUserId = organization.Owner.Id,
                    CreatedAt = now,
                });
                counter++;
            }
        }

        // One extra category-less-of-job overhead expense in an unused category keeps every default category in use.
        foreach (var category in categories.Where(c => !_monthly.Any(m => m.Category == c.Name)))
        {
            context.Expenses.Add(new Expense
            {
                Id = Guid.CreateVersion7(now.AddMilliseconds(counter++)),
                OrganizationId = organizationId,
                ExpenseDate = today.AddDays(-7),
                Amount = 1250.40m,
                CategoryId = category.Id,
                Supplier = null,
                PaymentStatus = PaymentStatus.Paid,
                PaidOn = today.AddDays(-7),
                CreatedByUserId = organization.Owner.Id,
                CreatedAt = now,
            });
        }
    }
}
