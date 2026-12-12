using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Targets.Constants;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;
using CoreValidationException = NArchitecture.Core.CrossCuttingConcerns.Exception.Types.ValidationException;
using CoreValidationExceptionModel = NArchitecture.Core.CrossCuttingConcerns.Exception.Types.ValidationExceptionModel;

namespace CompanyScorecard.Application.Features.Targets.Commands.SaveTargetYear;

/// <summary>One month of the save: <c>Amount</c> null = no target (an existing one is cleared); 0 is a target.</summary>
public sealed record TargetMonthInput(int Month, decimal? Amount);

/// <summary>
/// Saves the twelve months of one year in one request (Owner only, spec 0016 requirements 4 to 8). <c>Version</c> is the header's xmin the
/// caller read (null = it saw no target ever saved for the year). The organization comes from the token only.
/// </summary>
public sealed record SaveTargetYearCommand(int Year, uint? Version, IReadOnlyList<TargetMonthInput> Months)
    : IRequest<TargetYearResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.TargetWriters;
}

/// <summary>
/// Refuses a stale version at once (409, also when nothing changed), compares the twelve months with the saved ones, and for every month
/// that differs applies the change and writes one event (set, changed or cleared) — all in the one transaction of the save, conditional on
/// the header's xmin. A save that changes nothing writes nothing: no event, no save, the same version.
/// </summary>
public sealed class SaveTargetYearCommandHandler(
    IOrganizationCalendar calendar,
    ITargetRepository repository,
    TargetEventWriter eventWriter,
    TargetYearReader reader) : IRequestHandler<SaveTargetYearCommand, TargetYearResponse>
{
    public async Task<TargetYearResponse> Handle(SaveTargetYearCommand request, CancellationToken cancellationToken)
    {
        var today = await calendar.TodayAsync(cancellationToken);
        if (!TargetYearWindow.IsInside(request.Year, today))
        {
            throw new CoreValidationException([new CoreValidationExceptionModel { Property = "Year", Errors = [TargetsMessages.YearInvalid] }]);
        }

        var header = await repository.GetYearForUpdateAsync(request.Year, cancellationToken);
        if (header is null ? request.Version is not null : request.Version != header.Version)
        {
            throw new ConcurrencyConflictException(TargetsMessages.ConcurrencyConflict);
        }

        var saved = header is null ? [] : await repository.GetTargetsForUpdateAsync(header.Id, cancellationToken);
        var savedByMonth = saved.ToDictionary(t => t.Month.Month);
        var changes = request.Months
            .OrderBy(m => m.Month)
            .Select(m => (m.Month, Old: savedByMonth.TryGetValue(m.Month, out var row) ? row.Amount : (decimal?)null, New: m.Amount))
            .Where(c => c.Old != c.New)
            .ToList();
        if (changes.Count == 0)
        {
            return await reader.ReadAsync(request.Year, today, [], cancellationToken);
        }

        if (header is null)
        {
            header = new TargetYear { Id = Guid.CreateVersion7(), Year = request.Year, Metric = TargetMetric.CollectedRevenue };
            await repository.AddYearAsync(header, cancellationToken);
        }
        else
        {
            repository.ExpectVersion(header, request.Version!.Value);
        }

        foreach (var (month, oldAmount, newAmount) in changes)
        {
            var type = oldAmount is null ? TargetEventType.TargetSet : newAmount is null ? TargetEventType.TargetCleared : TargetEventType.TargetChanged;
            if (oldAmount is null)
            {
                await repository.AddTargetAsync(
                    new Target { TargetYearId = header.Id, Month = new DateOnly(request.Year, month, 1), Amount = newAmount!.Value },
                    cancellationToken);
            }
            else if (newAmount is null)
            {
                repository.RemoveTarget(savedByMonth[month]);
            }
            else
            {
                savedByMonth[month].Amount = newAmount.Value;
            }

            await eventWriter.WriteAsync(header.Id, request.Year, month, type, oldAmount, newAmount, cancellationToken);
        }

        await repository.SaveChangesAsync(cancellationToken);
        return await reader.ReadAsync(request.Year, today, changes.Select(c => c.Month).ToList(), cancellationToken);
    }
}
