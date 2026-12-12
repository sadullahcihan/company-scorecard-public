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

namespace CompanyScorecard.Application.Features.Jobs.Invoices;

/// <summary>
/// Cancels an invoice with a reason (requirement 12): only while it has no active collection; the record stays, marked
/// cancelled, and its item returns to PLANNED. The number stays reserved.
/// </summary>
public sealed record CancelInvoiceCommand(Guid JobId, Guid InvoiceId, string? Reason, uint? Version)
    : IRequest<JobDetailResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.JobWriters;
}

public sealed class CancelInvoiceCommandHandler(
    IJobRepository jobRepository,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    JobBusinessRules rules,
    JobEventWriter eventWriter,
    JobReader reader) : IRequestHandler<CancelInvoiceCommand, JobDetailResponse>
{
    public async Task<JobDetailResponse> Handle(CancelInvoiceCommand request, CancellationToken cancellationToken)
    {
        var job = await jobRepository.GetByIdAsync(request.JobId, cancellationToken);
        rules.JobShouldExist(job);
        rules.JobShouldBeAtVersion(job, request.Version!.Value);
        var (invoice, item) = await rules.RunFactRulesAsync(
            jobRepository,
            job.Id,
            request.Version!.Value,
            async () =>
            {
                var found = await jobRepository.GetInvoiceAsync(job.Id, request.InvoiceId, cancellationToken);
                rules.InvoiceShouldExist(found);
                rules.InvoiceShouldBeCancellable(found, await jobRepository.HasActiveCollectionAsync(found.Id, cancellationToken));
                var planItem = await jobRepository.GetPlanItemAsync(job.Id, found.PlanItemId, cancellationToken);
                rules.PlanItemShouldExist(planItem);
                return (found, planItem);
            },
            cancellationToken);

        var now = timeProvider.GetUtcNow();
        var reason = request.Reason!.Trim();
        invoice.CancelledAt = now;
        invoice.CancelledByUserId = currentUser.UserId ?? throw new InvalidOperationException("No signed-in user.");
        invoice.CancelReason = reason;

        job.LastChangedAt = now;
        await eventWriter.WriteAsync(job.Id, JobEventType.InvoiceCancelled, JobEventDetails.Cancelled(job.Number, item.Name, invoice.Number, invoice.Amount, reason), cancellationToken);
        jobRepository.ExpectVersion(job, request.Version!.Value);
        await jobRepository.SaveChangesAsync(cancellationToken);
        return await reader.GetDetailAsync(job.Id, cancellationToken);
    }
}

public sealed class CancelInvoiceCommandValidator : AbstractValidator<CancelInvoiceCommand>
{
    public CancelInvoiceCommandValidator()
    {
        RuleFor(c => c.JobId).NotEmpty();
        RuleFor(c => c.InvoiceId).NotEmpty();
        RuleFor(c => c.Reason).MustBeAReason().OverridePropertyName("reason");
        RuleFor(c => c.Version).MustCarryAVersion().OverridePropertyName("version");
    }
}
