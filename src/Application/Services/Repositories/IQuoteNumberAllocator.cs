namespace CompanyScorecard.Application.Services.Repositories;

/// <summary>Gives the next quote number of the current organization for a year (BR-1): sequential, never reused.</summary>
public interface IQuoteNumberAllocator
{
    /// <summary>
    /// Runs inside the request's transaction: the counter row stays locked until it commits, so concurrent
    /// creates of one organization and year get distinct consecutive numbers; a rollback returns the number.
    /// </summary>
    Task<int> NextAsync(int year, CancellationToken cancellationToken);
}
