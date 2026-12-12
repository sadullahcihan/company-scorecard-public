using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Persistence.Repositories;

public class QuoteNumberAllocator(ScorecardDbContext context, ICurrentUser currentUser) : IQuoteNumberAllocator
{
    public Task<int> NextAsync(int year, CancellationToken cancellationToken)
    {
        // The organization comes from the token only, never from a request.
        var organizationId = currentUser.OrganizationId
            ?? throw new AuthenticationFailedException(SecurityMessages.SessionEnded);
        return NextAsync(context, organizationId, year, cancellationToken);
    }

    /// <summary>
    /// The one numbering statement, also used by the Development demo-data seeder (which has no token and
    /// passes the organization it seeds).
    /// </summary>
    public static async Task<int> NextAsync(ScorecardDbContext context, Guid organizationId, int year, CancellationToken cancellationToken)
    {
        // T-2 — written reason for raw SQL on tenant data: EF has no atomic "increment or insert" and
        // this one statement is the whole numbering guarantee (BR-1, AC-1). It is fully parameterized and
        // touches exactly the (organization_id, year) row of the caller's organization. Inside the
        // request transaction the row lock serializes concurrent creates until commit; a rollback
        // returns the number. Per-organization numbering is covered by AC1_NumbersArePerOrganization.
        var numbers = await context.Database
            .SqlQuery<int>($"""
                INSERT INTO quote_number_counters (organization_id, year, last_number)
                VALUES ({organizationId}, {year}, 1)
                ON CONFLICT (organization_id, year) DO UPDATE SET last_number = quote_number_counters.last_number + 1
                RETURNING last_number AS "Value"
                """)
            .ToListAsync(cancellationToken);
        return numbers.Single();
    }
}
