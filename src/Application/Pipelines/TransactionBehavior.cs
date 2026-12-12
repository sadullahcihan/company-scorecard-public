using System.Transactions;
using CompanyScorecard.Application.Services.AfterCommit;
using Microsoft.Extensions.Logging;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Pipelines;

/// <summary>
/// Third pipeline step: runs a write request (<see cref="ITransactionalRequest"/>) in one ambient
/// transaction at <b>ReadCommitted</b>, PostgreSQL's default. Replaces the Core 2.0
/// <c>TransactionScopeBehavior</c>, whose <c>new TransactionScope(AsyncFlow)</c> takes System.Transactions'
/// default Serializable level; two concurrent quote creations would then fail with 40001 on the
/// number counter row instead of waiting for its lock (plan 0006, Risks).
/// </summary>
public sealed class TransactionBehavior<TRequest, TResponse>(IAfterCommitActions afterCommit, ILogger<TransactionBehavior<TRequest, TResponse>> logger) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>, ITransactionalRequest
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var options = new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted, Timeout = TransactionManager.DefaultTimeout };
        TResponse response;
        try
        {
            using var scope = new TransactionScope(TransactionScopeOption.Required, options, TransactionScopeAsyncFlowOption.Enabled);
            response = await next(cancellationToken);
            scope.Complete();
        }
        catch
        {
            afterCommit.Discard();
            throw;
        }

        // The scope is disposed without error: the transaction has committed (plan 0019 R1). A failing action never fails the commit.
        var failed = await afterCommit.RunAsync(CancellationToken.None);
        if (failed > 0)
        {
            logger.LogWarning("{Count} after-commit action(s) of {Request} failed", failed, typeof(TRequest).Name);
        }

        return response;
    }
}
