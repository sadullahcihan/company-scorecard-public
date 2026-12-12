using System.Diagnostics.CodeAnalysis;
using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Features.Jobs.Commands.SavePlan;
using CompanyScorecard.Application.Features.Jobs.Constants;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Rules;
using NArchitecture.Core.Application.Rules;
using NArchitecture.Core.CrossCuttingConcerns.Exception.Types;

namespace CompanyScorecard.Application.Features.Jobs.Rules;

public class JobBusinessRules : BaseBusinessRules
{
    /// <summary>
    /// The repository only sees the current organization (and, for Sales, their own jobs), so another organization's job
    /// or a colleague's arrives here as null and gets the same 404 as an id or number that does not exist.
    /// </summary>
    public void JobShouldExist<T>([NotNull] T? job)
        where T : class
    {
        if (job is null)
        {
            throw new NotFoundException(JobsMessages.JobNotFound);
        }
    }

    /// <summary>
    /// The version the caller read is still the job's. Checked before the other rules so a stale caller is told "changed in
    /// the meantime" (409) rather than a business message computed from data that has moved on; the conditional write at
    /// save time (<c>ExpectVersion</c>) is the backstop for a change that lands between this check and the save.
    /// </summary>
    public void JobShouldBeAtVersion(Job job, uint version)
    {
        if (job.Version != version)
        {
            throw new ConcurrencyConflictException(JobsMessages.ConcurrencyConflict);
        }
    }

    /// <summary>
    /// The same check against a version read fresh from the database (<c>GetCurrentVersionAsync</c>); a job that is gone
    /// (null version) is treated as moved on, so also a 409.
    /// </summary>
    public void JobShouldBeAtVersion(uint? currentVersion, uint version)
    {
        if (currentVersion != version)
        {
            throw new ConcurrencyConflictException(JobsMessages.ConcurrencyConflict);
        }
    }

    /// <summary>
    /// Runs the reads and fact-based rules that follow the version check (T-16). If one of them fails with a business, not-found
    /// or validation error, the failure may have been computed from data a concurrent writer changed after the check: the job's
    /// version is re-read (AsNoTracking) and, when it moved or the job is gone (null version, treated as moved on), the caller gets
    /// the 409 instead; otherwise the original exception is rethrown unchanged. The extra query runs only on failure.
    /// </summary>
    public async Task<T> RunFactRulesAsync<T>(IJobRepository jobRepository, Guid jobId, uint version, Func<Task<T>> factRules, CancellationToken cancellationToken)
    {
        try
        {
            return await factRules();
        }
        catch (Exception error) when (error is BusinessException or NotFoundException or ValidationException)
        {
            JobShouldBeAtVersion(await jobRepository.GetCurrentVersionAsync(jobId, cancellationToken), version);
            throw;
        }
    }

    /// <summary>Every item id sent belongs to this job (the repository only sees the caller's organization) and is sent once.</summary>
    public void PlanItemsShouldBelongToTheJob(IReadOnlyList<PlanItemInput> inputs, IReadOnlyList<PlanItem> stored)
    {
        var ids = inputs.Where(i => i.Id is not null).Select(i => i.Id!.Value).ToList();
        if (ids.Distinct().Count() != ids.Count)
        {
            throw new BusinessException(JobsMessages.PlanItemIdsMustBeDistinct);
        }

        var known = stored.Select(i => i.Id).ToHashSet();
        if (ids.Any(id => !known.Contains(id)))
        {
            throw new BusinessException(JobsMessages.PlanItemNotFound);
        }
    }

    /// <summary>
    /// Requirement 5: an item that has an invoice cannot be removed — even a cancelled one keeps its history (plan 0009, Risks) —
    /// and an item with an active invoice keeps its amount (its name, type and expected date may change).
    /// </summary>
    public void InvoicedItemsShouldStay(IReadOnlyList<PlanItemInput> inputs, IReadOnlyList<PlanItem> stored, IReadOnlyList<InvoicedItem> invoiced)
    {
        var sent = inputs.Where(i => i.Id is not null).ToDictionary(i => i.Id!.Value);
        var invoicedById = invoiced.ToDictionary(i => i.PlanItemId);

        foreach (var item in stored)
        {
            if (!invoicedById.TryGetValue(item.Id, out var facts))
            {
                continue;
            }

            if (!sent.TryGetValue(item.Id, out var input))
            {
                throw new BusinessException(JobsMessages.ItemWithInvoiceCannotBeRemoved(item.Name));
            }

            if (facts.HasActiveInvoice && input.Amount != item.Amount)
            {
                throw new BusinessException(JobsMessages.InvoicedItemAmountCannotChange(item.Name));
            }
        }
    }

    public void PlanItemShouldExist([NotNull] PlanItem? item)
    {
        if (item is null)
        {
            throw new NotFoundException(JobsMessages.PlanItemNotFound);
        }
    }

    public void InvoiceShouldExist([NotNull] Invoice? invoice)
    {
        if (invoice is null)
        {
            throw new NotFoundException(JobsMessages.InvoiceNotFound);
        }
    }

    public void CollectionShouldExist([NotNull] Collection? collection)
    {
        if (collection is null)
        {
            throw new NotFoundException(JobsMessages.CollectionNotFound);
        }
    }

    /// <summary>Requirement 6: an item has at most one active invoice.</summary>
    public void ItemShouldHaveNoActiveInvoice(PlanItem item, bool hasActiveInvoice)
    {
        if (hasActiveInvoice)
        {
            throw new BusinessException(JobsMessages.ItemAlreadyInvoiced(item.Name));
        }
    }

    /// <summary>
    /// Requirement 6, the checks that need the clock, the plan item or the stored numbers (the validator sees only the request):
    /// the number is unused in the organization (ignoring case, cancelled ones included), the date is not after today in the
    /// organization's zone, and the amount equals the item's. Every failing field is reported at once.
    /// </summary>
    public void InvoiceShouldBeValid(PlanItem item, bool numberExists, DateOnly invoiceDate, DateOnly today, decimal amount)
    {
        var errors = new List<ValidationExceptionModel>();
        if (numberExists)
        {
            errors.Add(new ValidationExceptionModel { Property = "number", Errors = [JobsMessages.InvoiceNumberAlreadyUsed] });
        }

        if (invoiceDate > today)
        {
            errors.Add(new ValidationExceptionModel { Property = "invoiceDate", Errors = [JobsMessages.InvoiceDateInFuture] });
        }

        if (amount != item.Amount)
        {
            errors.Add(new ValidationExceptionModel { Property = "amount", Errors = [JobsMessages.InvoiceAmountMustEqualItem(item.Amount)] });
        }

        ThrowIfAny(errors);
    }

    /// <summary>A cancelled invoice takes no more collections.</summary>
    public void InvoiceShouldAcceptCollections(Invoice invoice)
    {
        if (invoice.CancelledAt is not null)
        {
            throw new BusinessException(JobsMessages.CollectionOnCancelledInvoice);
        }
    }

    /// <summary>
    /// Requirement 7: the date is neither before the invoice date nor after today in the organization's zone, and the amount
    /// does not exceed what remains of the invoice (the message names the remaining). Every failing field is reported at once.
    /// </summary>
    public void CollectionShouldBeValid(Invoice invoice, DateOnly date, DateOnly today, decimal amount, decimal remaining)
    {
        var errors = new List<ValidationExceptionModel>();
        if (date < invoice.InvoiceDate)
        {
            errors.Add(new ValidationExceptionModel { Property = "date", Errors = [JobsMessages.CollectionDateBeforeInvoice] });
        }
        else if (date > today)
        {
            errors.Add(new ValidationExceptionModel { Property = "date", Errors = [JobsMessages.CollectionDateInFuture] });
        }

        if (amount > remaining)
        {
            errors.Add(new ValidationExceptionModel { Property = "amount", Errors = [JobsMessages.Overpayment(remaining)] });
        }

        ThrowIfAny(errors);
    }

    /// <summary>Requirement 12: an invoice is cancelled once, and only while it has no active collection.</summary>
    public void InvoiceShouldBeCancellable(Invoice invoice, bool hasActiveCollection)
    {
        if (invoice.CancelledAt is not null)
        {
            throw new BusinessException(JobsMessages.InvoiceAlreadyCancelled);
        }

        if (hasActiveCollection)
        {
            throw new BusinessException(JobsMessages.InvoiceHasActiveCollection);
        }
    }

    public void CollectionShouldBeCancellable(Collection collection)
    {
        if (collection.CancelledAt is not null)
        {
            throw new BusinessException(JobsMessages.CollectionAlreadyCancelled);
        }
    }

    private static void ThrowIfAny(List<ValidationExceptionModel> errors)
    {
        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }


    /// <summary>Requirement 4: the plan's sum equals the contract amount to the kuruş; the message names the amount and the direction.</summary>
    public void PlanShouldEqualContract(decimal contractAmount, decimal planAmount)
    {
        var difference = JobFigures.PlanDifference(contractAmount, planAmount);
        if (difference != 0m)
        {
            throw new BusinessException(JobsMessages.PlanDifference(difference));
        }
    }
}
