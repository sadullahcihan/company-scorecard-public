using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Persistence.Seeding.DemoTopUps;

/// <summary>
/// Runs every <see cref="IDemoDataTopUp"/> once per demo organization, in key order, each in one transaction with
/// its marker. The marker is one append-only <see cref="EventLog"/> row (<c>EntityType = "DemoSeed"</c>,
/// <c>EntityId</c> = the organization, <c>Event</c> = the key): no table, no migration, invisible to the quote
/// screens (they read events by quote id). The runner is called by the Development initializer only.
/// </summary>
public static class DemoTopUpRunner
{
    public const string MarkerEntityType = "DemoSeed";

    /// <param name="onlyOrganizationIds">Restricts the run to these organizations (tests); null = every organization.</param>
    public static async Task RunAllAsync(
        ScorecardDbContext context,
        TimeProvider timeProvider,
        CancellationToken cancellationToken = default,
        IReadOnlyCollection<Guid>? onlyOrganizationIds = null)
    {
        var topUps = Discover();
        if (topUps.Count == 0)
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var organizations = await context.Organizations.AsNoTracking().OrderBy(o => o.CreatedAt).ThenBy(o => o.Id).ToListAsync(cancellationToken);

        foreach (var organization in organizations.Where(o => onlyOrganizationIds is null || onlyOrganizationIds.Contains(o.Id)))
        {
            // T-2 — written reason: no signed-in user at start-up, so the tenant filter would hide every row. Each
            // read is scoped to the one organization being topped up; the markers and quotes written carry its id.
            var users = await context.Users.IgnoreQueryFilters().Where(u => u.OrganizationId == organization.Id).ToListAsync(cancellationToken);
            var owner = users.OrderBy(u => u.Email, StringComparer.Ordinal).FirstOrDefault(u => u.Role == Role.Owner);
            var sales = users.OrderBy(u => u.Email, StringComparer.Ordinal).FirstOrDefault(u => u.Role == Role.Sales);
            var customers = (await context.Customers.IgnoreQueryFilters().Where(c => c.OrganizationId == organization.Id).ToListAsync(cancellationToken))
                .OrderBy(c => c.Title, StringComparer.Ordinal)
                .ToList();
            if (owner is null || sales is null || customers.Count == 0)
            {
                continue;
            }

            var demoOrganization = new DemoOrganization(organization, owner, sales, customers);
            foreach (var topUp in topUps)
            {
                var key = topUp.Key;

                // T-2 — same written reason; the marker lookup is scoped to this organization and key.
                var alreadyApplied = await context.EventLogs.IgnoreQueryFilters()
                    .AnyAsync(e => e.OrganizationId == organization.Id && e.EntityType == MarkerEntityType && e.EntityId == organization.Id && e.Event == key, cancellationToken);
                if (alreadyApplied)
                {
                    continue;
                }

                await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
                await topUp.ApplyAsync(context, demoOrganization, now, cancellationToken);
                context.EventLogs.Add(new EventLog
                {
                    Id = Guid.CreateVersion7(now),
                    OrganizationId = organization.Id,
                    EntityType = MarkerEntityType,
                    EntityId = organization.Id,
                    Event = key,
                    ActorUserId = owner.Id,
                    CreatedAt = now,
                });
                await context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
        }
    }

    /// <summary>Every implementation in this assembly, in ordinal key order; two with one key is a programming error.</summary>
    public static IReadOnlyList<IDemoDataTopUp> Discover()
    {
        var topUps = typeof(IDemoDataTopUp).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IDemoDataTopUp).IsAssignableFrom(t))
            .Select(t => (IDemoDataTopUp)Activator.CreateInstance(t)!)
            .OrderBy(t => t.Key, StringComparer.Ordinal)
            .ToList();

        var duplicate = topUps.GroupBy(t => t.Key, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidOperationException($"Two demo top-ups share the key '{duplicate.Key}'.");
        }

        return topUps;
    }
}
