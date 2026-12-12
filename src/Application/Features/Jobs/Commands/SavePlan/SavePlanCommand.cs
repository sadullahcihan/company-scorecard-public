using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Jobs.Constants;
using CompanyScorecard.Application.Features.Jobs.Dtos;
using CompanyScorecard.Application.Features.Jobs.Rules;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Jobs.Commands.SavePlan;

/// <summary>One item of the plan as sent: <c>Id</c> set = update that item, null = a new item. <c>Type</c> is the API name (INSTALLMENT, PROGRESS_PAYMENT).</summary>
public sealed record PlanItemInput(Guid? Id, string? Name, string? Type, DateOnly? ExpectedDate, decimal? Amount);

/// <summary>
/// The whole plan of a job, saved in one step (spec 0009 requirements 3 and 4): items with an id are updated, without one added,
/// absent ones removed. Its sum must equal the contract amount to the kuruş, or nothing is saved.
/// </summary>
public sealed record SavePlanCommand(Guid JobId, IReadOnlyList<PlanItemInput>? Items, uint? Version)
    : IRequest<JobDetailResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.JobWriters;
}

public sealed class SavePlanCommandHandler(
    IJobRepository jobRepository,
    TimeProvider timeProvider,
    JobBusinessRules rules,
    JobEventWriter eventWriter,
    JobReader reader) : IRequestHandler<SavePlanCommand, JobDetailResponse>
{
    public async Task<JobDetailResponse> Handle(SavePlanCommand request, CancellationToken cancellationToken)
    {
        var job = await jobRepository.GetByIdAsync(request.JobId, cancellationToken);
        rules.JobShouldExist(job);
        rules.JobShouldBeAtVersion(job, request.Version!.Value);

        var inputs = request.Items!;
        var planAmount = inputs.Sum(i => i.Amount!.Value);
        var stored = await rules.RunFactRulesAsync(
            jobRepository,
            job.Id,
            request.Version!.Value,
            async () =>
            {
                var items = await jobRepository.GetPlanItemsAsync(job.Id, cancellationToken);
                var invoiced = await jobRepository.GetInvoicedItemsAsync(job.Id, cancellationToken);
                rules.PlanItemsShouldBelongToTheJob(inputs, items);
                rules.InvoicedItemsShouldStay(inputs, items, invoiced);
                rules.PlanShouldEqualContract(job.ContractAmount, planAmount);
                return items;
            },
            cancellationToken);

        var byId = stored.ToDictionary(i => i.Id);
        var keep = new HashSet<Guid>();
        for (var position = 0; position < inputs.Count; position++)
        {
            var input = inputs[position];
            JobWireNames.TryParsePlanItemType(input.Type, out var type);
            if (input.Id is { } id)
            {
                var item = byId[id];
                item.Position = position;
                item.Name = input.Name!.Trim();
                item.Type = type;
                item.ExpectedDate = input.ExpectedDate!.Value;
                item.Amount = input.Amount!.Value;
                keep.Add(id);
            }
            else
            {
                await jobRepository.AddPlanItemAsync(
                    new PlanItem
                    {
                        JobId = job.Id,
                        Position = position,
                        Name = input.Name!.Trim(),
                        Type = type,
                        ExpectedDate = input.ExpectedDate!.Value,
                        Amount = input.Amount!.Value,
                    },
                    cancellationToken);
            }
        }

        foreach (var item in stored.Where(i => !keep.Contains(i.Id)))
        {
            jobRepository.RemovePlanItem(item);
        }

        job.LastChangedAt = timeProvider.GetUtcNow();
        await eventWriter.WriteAsync(job.Id, JobEventType.PlanSaved, JobEventDetails.PlanSaved(job.Number, inputs.Count, planAmount), cancellationToken);
        jobRepository.ExpectVersion(job, request.Version!.Value);
        await jobRepository.SaveChangesAsync(cancellationToken);
        return await reader.GetDetailAsync(job.Id, cancellationToken);
    }
}

public sealed class PlanItemInputValidator : AbstractValidator<PlanItemInput>
{
    public PlanItemInputValidator()
    {
        RuleFor(i => i.Name).Cascade(CascadeMode.Stop)
            .Must(name => !string.IsNullOrWhiteSpace(name)).WithMessage(JobsMessages.ItemNameRequired)
            .Must(name => name!.Trim().Length <= 100).WithMessage(JobsMessages.ItemNameTooLong)
            .OverridePropertyName("name");
        RuleFor(i => i.Type).Must(type => JobWireNames.TryParsePlanItemType(type, out _)).WithMessage(JobsMessages.ItemTypeInvalid)
            .OverridePropertyName("type");
        RuleFor(i => i.ExpectedDate).Must(date => date is not null).WithMessage(JobsMessages.ItemDateRequired)
            .OverridePropertyName("expectedDate");
        RuleFor(i => i.Amount).MustBeAJobAmount().OverridePropertyName("amount");
    }
}

public sealed class SavePlanCommandValidator : AbstractValidator<SavePlanCommand>
{
    public const int MaxItems = 60;

    public SavePlanCommandValidator()
    {
        RuleFor(c => c.JobId).NotEmpty();
        RuleFor(c => c.Items).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage(JobsMessages.ItemsRequired)
            .Must(items => items!.Count <= MaxItems).WithMessage(JobsMessages.TooManyItems)
            .OverridePropertyName("items");
        RuleForEach(c => c.Items).SetValidator(new PlanItemInputValidator()).OverridePropertyName("items");
        RuleFor(c => c.Version).MustCarryAVersion().OverridePropertyName("version");
    }
}
