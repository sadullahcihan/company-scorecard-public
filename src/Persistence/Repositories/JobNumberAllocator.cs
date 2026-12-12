using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Persistence.Repositories;

public class JobNumberAllocator(ScorecardDbContext context, ICurrentUser currentUser) : IJobNumberAllocator
{
    public Task<int> NextAsync(CancellationToken cancellationToken)
    {
        // The organization comes from the token only, never from a request.
        var organizationId = currentUser.OrganizationId
            ?? throw new AuthenticationFailedException(SecurityMessages.SessionEnded);
        return NextAsync(context, organizationId, cancellationToken);
    }

    public async Task<int> PeekNextAsync(CancellationToken cancellationToken)
    {
        // Through the tenant-filtered DbSet: only the caller's own counter row can be read.
        var last = await context.JobNumberCounters.AsNoTracking().Select(c => (int?)c.LastNumber).SingleOrDefaultAsync(cancellationToken);
        return (last ?? 0) + 1;
    }

    /// <summary>
    /// The one numbering statement, also used by the Development demo-data seeders (which have no token and pass the
    /// organization they seed).
    /// </summary>
    public static async Task<int> NextAsync(ScorecardDbContext context, Guid organizationId, CancellationToken cancellationToken)
    {
        // T-2 — written reason for raw SQL on tenant data: EF has no atomic "increment or insert" and this one statement is
        // the whole numbering guarantee (spec 0009 requirement 1, AC-1). It is fully parameterized and touches exactly the
        // organization_id row of the caller's organization. Inside the closing transaction the row lock serializes two
        // quotes won at once until commit; a rollback returns the number. Per-organization numbering is covered by
        // AC1_TwoQuotesWonTogether_GetDistinctConsecutiveNumbers and AC2_OrganizationsAreNumberedIndependently.
        var numbers = await context.Database
            .SqlQuery<int>($"""
                INSERT INTO job_number_counters (organization_id, last_number)
                VALUES ({organizationId}, 1)
                ON CONFLICT (organization_id) DO UPDATE SET last_number = job_number_counters.last_number + 1
                RETURNING last_number AS "Value"
                """)
            .ToListAsync(cancellationToken);
        return numbers.Single();
    }
}
