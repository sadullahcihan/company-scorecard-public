using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Jobs.Constants;
using CompanyScorecard.Application.Features.Jobs.Dtos;
using CompanyScorecard.Application.Features.Jobs.Rules;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Enums;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Jobs.Terms;

/// <summary>Changes the job's payment term, 0–365 days (requirement 8). It applies to invoices recorded later; due dates already stored never move.</summary>
public sealed record ChangePaymentTermCommand(Guid JobId, int? Days, uint? Version)
    : IRequest<JobDetailResponse>, ISecuredRequest, ITransactionalRequest
{
    public const int MaxDays = 365;

    public string[] Roles => RoleSets.JobWriters;
}

public sealed class ChangePaymentTermCommandHandler(
    IJobRepository jobRepository,
    TimeProvider timeProvider,
    JobBusinessRules rules,
    JobEventWriter eventWriter,
    JobReader reader) : IRequestHandler<ChangePaymentTermCommand, JobDetailResponse>
{
    public async Task<JobDetailResponse> Handle(ChangePaymentTermCommand request, CancellationToken cancellationToken)
    {
        var job = await jobRepository.GetByIdAsync(request.JobId, cancellationToken);
        rules.JobShouldExist(job);
        rules.JobShouldBeAtVersion(job, request.Version!.Value);

        job.PaymentTermDays = request.Days!.Value;
        job.LastChangedAt = timeProvider.GetUtcNow();
        await eventWriter.WriteAsync(job.Id, JobEventType.PaymentTermChanged, JobEventDetails.PaymentTermChanged(job.Number, job.PaymentTermDays), cancellationToken);
        jobRepository.ExpectVersion(job, request.Version!.Value);
        await jobRepository.SaveChangesAsync(cancellationToken);
        return await reader.GetDetailAsync(job.Id, cancellationToken);
    }
}

public sealed class ChangePaymentTermCommandValidator : AbstractValidator<ChangePaymentTermCommand>
{
    public ChangePaymentTermCommandValidator()
    {
        RuleFor(c => c.JobId).NotEmpty();
        RuleFor(c => c.Days).Must(days => days is >= 0 and <= ChangePaymentTermCommand.MaxDays).WithMessage(JobsMessages.TermInvalid)
            .OverridePropertyName("days");
        RuleFor(c => c.Version).MustCarryAVersion().OverridePropertyName("version");
    }
}
