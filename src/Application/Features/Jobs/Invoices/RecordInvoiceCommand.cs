using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Jobs.Constants;
using CompanyScorecard.Application.Features.Jobs.Dtos;
using CompanyScorecard.Application.Features.Jobs.Rules;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Domain.Rules;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Jobs.Invoices;

/// <summary>
/// Records the invoice of a planned item (spec 0009 requirement 6): number, date and the item's own amount; the due date is the
/// date plus the job's payment term as it is now, copied onto the invoice. The plan is not changed.
/// </summary>
public sealed record RecordInvoiceCommand(Guid JobId, Guid PlanItemId, string? Number, DateOnly? InvoiceDate, decimal? Amount, uint? Version)
    : IRequest<JobDetailResponse>, ISecuredRequest, ITransactionalRequest
{
    public const int MaxNumberLength = 40;

    public string[] Roles => RoleSets.JobWriters;
}

public sealed class RecordInvoiceCommandHandler(
    IJobRepository jobRepository,
    IOrganizationCalendar calendar,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    JobBusinessRules rules,
    JobEventWriter eventWriter,
    JobReader reader) : IRequestHandler<RecordInvoiceCommand, JobDetailResponse>
{
    public async Task<JobDetailResponse> Handle(RecordInvoiceCommand request, CancellationToken cancellationToken)
    {
        var job = await jobRepository.GetByIdAsync(request.JobId, cancellationToken);
        rules.JobShouldExist(job);
        rules.JobShouldBeAtVersion(job, request.Version!.Value);
        var number = request.Number!.Trim();
        var invoiceDate = request.InvoiceDate!.Value;
        var amount = request.Amount!.Value;
        var item = await rules.RunFactRulesAsync(
            jobRepository,
            job.Id,
            request.Version!.Value,
            async () =>
            {
                var planItem = await jobRepository.GetPlanItemAsync(job.Id, request.PlanItemId, cancellationToken);
                rules.PlanItemShouldExist(planItem);
                rules.ItemShouldHaveNoActiveInvoice(planItem, await jobRepository.HasActiveInvoiceAsync(planItem.Id, cancellationToken));
                rules.InvoiceShouldBeValid(
                    planItem,
                    await jobRepository.InvoiceNumberExistsAsync(number, cancellationToken),
                    invoiceDate,
                    await calendar.TodayAsync(cancellationToken),
                    amount);
                return planItem;
            },
            cancellationToken);

        await jobRepository.AddInvoiceAsync(
            new Invoice
            {
                JobId = job.Id,
                PlanItemId = item.Id,
                Number = number,
                InvoiceDate = invoiceDate,
                Amount = amount,
                PaymentTermDays = job.PaymentTermDays,
                DueDate = Overdue.DueDate(invoiceDate, job.PaymentTermDays),
                CreatedByUserId = currentUser.UserId ?? throw new InvalidOperationException("No signed-in user."),
            },
            cancellationToken);

        job.LastChangedAt = timeProvider.GetUtcNow();
        await eventWriter.WriteAsync(job.Id, JobEventType.InvoiceRecorded, JobEventDetails.InvoiceRecorded(job.Number, item.Name, number, amount), cancellationToken);
        jobRepository.ExpectVersion(job, request.Version!.Value);
        await jobRepository.SaveChangesAsync(cancellationToken);
        return await reader.GetDetailAsync(job.Id, cancellationToken);
    }
}

public sealed class RecordInvoiceCommandValidator : AbstractValidator<RecordInvoiceCommand>
{
    public RecordInvoiceCommandValidator()
    {
        RuleFor(c => c.JobId).NotEmpty();
        RuleFor(c => c.PlanItemId).NotEmpty();
        RuleFor(c => c.Number).Cascade(CascadeMode.Stop)
            .Must(number => !string.IsNullOrWhiteSpace(number)).WithMessage(JobsMessages.InvoiceNumberRequired)
            .Must(number => number!.Trim().Length <= RecordInvoiceCommand.MaxNumberLength).WithMessage(JobsMessages.InvoiceNumberTooLong)
            .OverridePropertyName("number");
        RuleFor(c => c.InvoiceDate).Must(date => date is not null).WithMessage(JobsMessages.InvoiceDateRequired)
            .OverridePropertyName("invoiceDate");
        RuleFor(c => c.Amount).MustBeAJobAmount().OverridePropertyName("amount");
        RuleFor(c => c.Version).MustCarryAVersion().OverridePropertyName("version");
    }
}
