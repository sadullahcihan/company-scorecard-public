using System.Transactions;
using CompanyScorecard.Application.Pipelines;
using CompanyScorecard.Application.Services.AfterCommit;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>Spec 0019 plan R1: queued work runs only after the transaction behavior's scope completed without error.</summary>
[Trait("Category", "Unit")]
public class AfterCommitActionsTests
{
    private readonly AfterCommitActions _queue = new();

    [Fact]
    public async Task RunsOnCommit_Once()
    {
        var ran = 0;
        var behavior = NewBehavior();

        var result = await behavior.Handle(new Request(), _ =>
        {
            _queue.Enqueue(_ =>
            {
                ran++;
                return Task.CompletedTask;
            });
            ran.ShouldBe(0, "not before the commit");
            return Task.FromResult(7);
        }, CancellationToken.None);

        result.ShouldBe(7);
        ran.ShouldBe(1);
        (await _queue.RunAsync(CancellationToken.None)).ShouldBe(0);
        ran.ShouldBe(1, "the queue is emptied");
    }

    [Fact]
    public async Task DoesNotRunOnFailure_AndQueueIsDropped()
    {
        var ran = 0;
        var behavior = NewBehavior();

        await Should.ThrowAsync<InvalidOperationException>(() => behavior.Handle(new Request(), _ =>
        {
            _queue.Enqueue(_ =>
            {
                ran++;
                return Task.CompletedTask;
            });
            throw new InvalidOperationException("boom");
        }, CancellationToken.None));

        ran.ShouldBe(0);
        (await _queue.RunAsync(CancellationToken.None)).ShouldBe(0);
        ran.ShouldBe(0);
    }

    [Fact]
    public async Task FailingAction_DoesNotFailTheCommit_AndTheOthersStillRun()
    {
        var ran = 0;
        var behavior = NewBehavior();

        var result = await behavior.Handle(new Request(), _ =>
        {
            _queue.Enqueue(_ => throw new InvalidOperationException("clear failed"));
            _queue.Enqueue(_ =>
            {
                ran++;
                return Task.CompletedTask;
            });
            return Task.FromResult(3);
        }, CancellationToken.None);

        result.ShouldBe(3);
        ran.ShouldBe(1);
    }

    [Fact]
    public async Task ActionRunsOutsideTheTransaction()
    {
        Transaction? during = null;
        var behavior = NewBehavior();

        await behavior.Handle(new Request(), _ =>
        {
            _queue.Enqueue(_ =>
            {
                during = Transaction.Current;
                return Task.CompletedTask;
            });
            Transaction.Current.ShouldNotBeNull();
            return Task.FromResult(1);
        }, CancellationToken.None);

        during.ShouldBeNull();
    }

    [Fact]
    public async Task FailingAction_IsLoggedByTypeName_NeverByMessage()
    {
        var log = new CapturingLogger();
        var queue = new AfterCommitActions(log);
        queue.Enqueue(_ => throw new InvalidOperationException("secret-detail"));

        (await queue.RunAsync(CancellationToken.None)).ShouldBe(1);

        log.Lines.Count.ShouldBe(1);
        log.Lines[0].ShouldContain(nameof(InvalidOperationException));
        log.Lines[0].ShouldNotContain("secret-detail");
    }

    private sealed class CapturingLogger : ILogger<AfterCommitActions>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Add(formatter(state, exception) + (exception is null ? "" : " | " + exception.Message));
    }

    private TransactionBehavior<Request, int> NewBehavior() => new(_queue, NullLogger<TransactionBehavior<Request, int>>.Instance);

    private sealed record Request : IRequest<int>, ITransactionalRequest;
}
