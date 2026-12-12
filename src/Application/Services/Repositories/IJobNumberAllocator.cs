namespace CompanyScorecard.Application.Services.Repositories;

/// <summary>Gives the next job number of the current organization (spec 0009 requirement 1): sequential, never reused.</summary>
public interface IJobNumberAllocator
{
    /// <summary>
    /// Runs inside the closing transaction: the counter row stays locked until it commits, so two quotes won at once get
    /// distinct consecutive numbers; a rollback (the job could not be created) returns the number.
    /// </summary>
    Task<int> NextAsync(CancellationToken cancellationToken);

    /// <summary>The number the next win would get — advisory, nothing is reserved.</summary>
    Task<int> PeekNextAsync(CancellationToken cancellationToken);
}
