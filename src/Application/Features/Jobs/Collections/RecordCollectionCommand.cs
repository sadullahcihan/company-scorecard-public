using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Jobs.Constants;
using CompanyScorecard.Application.Features.Jobs.Dtos;
using CompanyScorecard.Application.Features.Jobs.Rules;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Jobs.Collections;

/// <summary>
/// Records money received against an invoice (requirement 7), possibly a part of it. The amount may not exceed what remains;
/// two collections written at once cannot both pass: every write carries the job's version and moves the job row.
/// </summary>
public sealed record RecordCollectionCommand(Guid JobId, Guid InvoiceId, DateOnly? Date, decimal? Amount, string? Note, uint? Version)
    : IRequest<JobDetailResponse>, ISecuredRequest, ITransactionalRequest
{
    public const int MaxNoteLength = 200;

    public string[] Roles => RoleSets.JobWriters;
}

public sealed class RecordCollectionCommandHandler(
    IJobRepository jobRepository,
    IOrganizationCalendar calendar,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    JobBusinessRules rules,
    JobEventWriter eventWriter,
    JobReader reader) : IRequestHandler<RecordCollectionCommand, JobDetailResponse>
{
    public async Task<JobDetailResponse> Handle(RecordCollectionCommand request, CancellationToken cancellationToken)
    {
        var job = await jobRepository.GetByIdAsync(request.JobId, cancellationToken);
        rules.JobShouldExist(job);
        rules.JobShouldBeAtVersion(job, request.Version!.Value);
        var date = request.Date!.Value;
        var amount = request.Amount!.Value;
        var (invoice, item) = await rules.RunFactRulesAsync(
            jobRepository,
            job.Id,
            request.Version!.Value,
            async () =>
            {
                var found = await jobRepository.GetInvoiceAsync(job.Id, request.InvoiceId, cancellationToken);
                rules.InvoiceShouldExist(found);
                rules.InvoiceShouldAcceptCollections(found);
                var planItem = await jobRepository.GetPlanItemAsync(job.Id, found.PlanItemId, cancellationToken);
                rules.PlanItemShouldExist(planItem);
                var remaining = found.Amount - await jobRepository.GetCollectedAsync(found.Id, cancellationToken);
                rules.CollectionShouldBeValid(found, date, await calendar.TodayAsync(cancellationToken), amount, remaining);
                return (found, planItem);
            },
            cancellationToken);

        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        await jobRepository.AddCollectionAsync(
            new Collection
            {
                JobId = job.Id,
                InvoiceId = invoice.Id,
                CollectionDate = date,
                Amount = amount,
                Note = note,
                CreatedByUserId = currentUser.UserId ?? throw new InvalidOperationException("No signed-in user."),
            },
            cancellationToken);

        job.LastChangedAt = timeProvider.GetUtcNow();
        await eventWriter.WriteAsync(job.Id, JobEventType.CollectionRecorded, JobEventDetails.CollectionRecorded(job.Number, item.Name, invoice.Number, amount, date), cancellationToken);
        jobRepository.ExpectVersion(job, request.Version!.Value);
        await jobRepository.SaveChangesAsync(cancellationToken);
        return await reader.GetDetailAsync(job.Id, cancellationToken);
    }
}

public sealed class RecordCollectionCommandValidator : AbstractValidator<RecordCollectionCommand>
{
    public RecordCollectionCommandValidator()
    {
        RuleFor(c => c.JobId).NotEmpty();
        RuleFor(c => c.InvoiceId).NotEmpty();
        RuleFor(c => c.Date).Must(date => date is not null).WithMessage(JobsMessages.CollectionDateRequired)
            .OverridePropertyName("date");
        RuleFor(c => c.Amount).MustBeAJobAmount().OverridePropertyName("amount");
        RuleFor(c => c.Note).Must(note => note is null || note.Trim().Length <= RecordCollectionCommand.MaxNoteLength).WithMessage(JobsMessages.NoteTooLong)
            .OverridePropertyName("note");
        RuleFor(c => c.Version).MustCarryAVersion().OverridePropertyName("version");
    }
}
