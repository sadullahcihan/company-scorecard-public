using System.Transactions;
using CompanyScorecard.Application.Pipelines;
using CompanyScorecard.Application.Services.AfterCommit;
using Microsoft.Extensions.Logging.Abstractions;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>Plan 0006 Risks: the request transaction is ReadCommitted (Core's TransactionScope default is Serializable).</summary>
[Trait("Category", "Unit")]
public class TransactionBehaviorTests
{
    private sealed record Ping : IRequest<string>, ITransactionalRequest;

    [Fact]
    public async Task Handler_RunsInAReadCommittedAmbientTransaction_ThatCommitsOnSuccess()
    {
        TransactionStatus? finalStatus = null;
        IsolationLevel? level = null;
        var behavior = new TransactionBehavior<Ping, string>(new AfterCommitActions(), NullLogger<TransactionBehavior<Ping, string>>.Instance);

        var result = await behavior.Handle(new Ping(), async _ =>
        {
            Transaction.Current!.TransactionCompleted += (_, e) => finalStatus = e.Transaction!.TransactionInformation.Status;
            await Task.Yield();
            level = Transaction.Current?.IsolationLevel;
            return "pong";
        }, TestContext.Current.CancellationToken);

        result.ShouldBe("pong");
        level.ShouldBe(IsolationLevel.ReadCommitted);
        finalStatus.ShouldBe(TransactionStatus.Committed);
        Transaction.Current.ShouldBeNull();
    }

    [Fact]
    public async Task Handler_Failure_RollsTheTransactionBack()
    {
        TransactionStatus? finalStatus = null;
        var behavior = new TransactionBehavior<Ping, string>(new AfterCommitActions(), NullLogger<TransactionBehavior<Ping, string>>.Instance);

        await Should.ThrowAsync<InvalidOperationException>(() => behavior.Handle(new Ping(), _ =>
        {
            Transaction.Current!.TransactionCompleted += (_, e) => finalStatus = e.Transaction!.TransactionInformation.Status;
            throw new InvalidOperationException("boom");
        }, TestContext.Current.CancellationToken));

        finalStatus.ShouldBe(TransactionStatus.Aborted);
        Transaction.Current.ShouldBeNull();
    }
}
