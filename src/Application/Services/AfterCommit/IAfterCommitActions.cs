namespace CompanyScorecard.Application.Services.AfterCommit;

/// <summary>
/// Work that must run only after the request's transaction has committed (spec 0019, plan R1). <see cref="TransactionBehavior{TRequest,TResponse}"/>
/// runs the queue once the transaction scope was disposed without error; on a failure the queue is dropped. A failing action is logged
/// and never fails the committed request.
/// </summary>
public interface IAfterCommitActions
{
    void Enqueue(Func<CancellationToken, Task> action);

    /// <summary>Runs and empties the queue. Returns the number of actions that failed.</summary>
    Task<int> RunAsync(CancellationToken cancellationToken);

    /// <summary>Drops everything queued (the transaction did not commit).</summary>
    void Discard();
}
