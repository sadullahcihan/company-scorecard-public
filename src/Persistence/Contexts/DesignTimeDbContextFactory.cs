using CompanyScorecard.Application.Services;
using CompanyScorecard.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CompanyScorecard.Persistence.Contexts;

/// <summary>
/// Used only by `dotnet ef migrations add`. Generating a migration never connects, so the connection
/// string carries no secret and no real host.
/// </summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ScorecardDbContext>
{
    public ScorecardDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ScorecardDbContext>()
            .UseNpgsql("Host=design-time-only;Database=scorecard")
            .Options;
        return new ScorecardDbContext(options, new NoUser(), TimeProvider.System);
    }

    private sealed class NoUser : ICurrentUser
    {
        public bool IsAuthenticated => false;

        public Guid? UserId => null;

        public Guid? OrganizationId => null;

        public Role? Role => null;

        public int? AccessVersion => null;
    }
}
