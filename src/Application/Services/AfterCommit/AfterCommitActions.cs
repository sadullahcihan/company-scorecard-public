using Microsoft.Extensions.Logging;

namespace CompanyScorecard.Application.Services.AfterCommit;

/// <summary>The scoped queue behind <see cref="IAfterCommitActions"/>.</summary>
public sealed class AfterCommitActions(ILogger<AfterCommitActions>? logger = null) : IAfterCommitActions
{
    private readonly List<Func<CancellationToken, Task>> _actions = [];

    public void Enqueue(Func<CancellationToken, Task> action) => _actions.Add(action);

    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var actions = _actions.ToArray();
        _actions.Clear();
        var failed = 0;
        foreach (var action in actions)
        {
            try
            {
                await action(cancellationToken);
            }
            catch (Exception ex)
            {
                failed++;
                // The type name only: a message could carry data the action handled.
                logger?.LogWarning("An after-commit action failed: {ExceptionType}", ex.GetType().Name);
            }
        }

        return failed;
    }

    public void Discard() => _actions.Clear();
}
