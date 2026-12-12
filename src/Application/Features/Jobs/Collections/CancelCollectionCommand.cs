using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Jobs.Dtos;
using CompanyScorecard.Application.Features.Jobs.Rules;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Enums;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Jobs.Collections;

/// <summary>Cancels a collection with a reason (requirement 12): the record stays, marked cancelled, and the remaining is open again.</summary>
public sealed record CancelCollectionCommand(Guid JobId, Guid CollectionId, string? Reason, uint? Version)
    : IRequest<JobDetailResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.JobWriters;
}

public sealed class CancelCollectionCommandHandler(
    IJobRepository jobRepository,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    JobBusinessRules rules,
    JobEventWriter eventWriter,
    JobReader reader) : IRequestHandler<CancelCollectionCommand, JobDetailResponse>
{
    public async Task<JobDetailResponse> Handle(CancelCollectionCommand request, CancellationToken cancellationToken)
    {
        var job = await jobRepository.GetByIdAsync(request.JobId, cancellationToken);
        rules.JobShouldExist(job);
        rules.JobShouldBeAtVersion(job, request.Version!.Value);
        var (collection, invoice, item) = await rules.RunFactRulesAsync(
            jobRepository,
            job.Id,
            request.Version!.Value,
            async () =>
            {
                var found = await jobRepository.GetCollectionAsync(job.Id, request.CollectionId, cancellationToken);
                rules.CollectionShouldExist(found);
                rules.CollectionShouldBeCancellable(found);
                var foundInvoice = await jobRepository.GetInvoiceAsync(job.Id, found.InvoiceId, cancellationToken);
                rules.InvoiceShouldExist(foundInvoice);
                var planItem = await jobRepository.GetPlanItemAsync(job.Id, foundInvoice.PlanItemId, cancellationToken);
                rules.PlanItemShouldExist(planItem);
                return (found, foundInvoice, planItem);
            },
            cancellationToken);

        var now = timeProvider.GetUtcNow();
        var reason = request.Reason!.Trim();
        collection.CancelledAt = now;
        collection.CancelledByUserId = currentUser.UserId ?? throw new InvalidOperationException("No signed-in user.");
        collection.CancelReason = reason;

        job.LastChangedAt = now;
        await eventWriter.WriteAsync(job.Id, JobEventType.CollectionCancelled, JobEventDetails.Cancelled(job.Number, item.Name, invoice.Number, collection.Amount, reason), cancellationToken);
        jobRepository.ExpectVersion(job, request.Version!.Value);
        await jobRepository.SaveChangesAsync(cancellationToken);
        return await reader.GetDetailAsync(job.Id, cancellationToken);
    }
}

public sealed class CancelCollectionCommandValidator : AbstractValidator<CancelCollectionCommand>
{
    public CancelCollectionCommandValidator()
    {
        RuleFor(c => c.JobId).NotEmpty();
        RuleFor(c => c.CollectionId).NotEmpty();
        RuleFor(c => c.Reason).MustBeAReason().OverridePropertyName("reason");
        RuleFor(c => c.Version).MustCarryAVersion().OverridePropertyName("version");
    }
}
