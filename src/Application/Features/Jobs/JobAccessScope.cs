using CompanyScorecard.Application.Services;
using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Features.Jobs;

/// <summary>
/// Spec 0009 requirement 14: Sales sees only the jobs of quotes they are responsible for, every other role sees all of
/// the organization's jobs. Passed into every <see cref="Services.Repositories.IJobRepository"/> read.
/// </summary>
public sealed class JobAccessScope(ICurrentUser currentUser)
{
    /// <summary>The caller's id for Sales, null otherwise. A Sales caller without an id matches nothing (fail-closed).</summary>
    public Guid? OnlyResponsibleId => currentUser.Role == Role.Sales ? currentUser.UserId ?? Guid.Empty : null;
}
