using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Features.Jobs.Collections;
using CompanyScorecard.Application.Features.Jobs.Commands.SavePlan;
using CompanyScorecard.Application.Features.Jobs.Constants;
using CompanyScorecard.Application.Features.Jobs.Invoices;
using CompanyScorecard.Application.Features.Jobs.Rules;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using Microsoft.Extensions.Time.Testing;
using NArchitecture.Core.CrossCuttingConcerns.Exception.Types;
using NSubstitute;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>
/// Spec 0009 requirement 15 (T-16), plan fix-3 F-1/F-2: a fact-based rule failure raised from reads taken after the version check
/// is re-checked against the version read fresh; a job that moved on is a 409, a current caller keeps the 400/404. Each handler
/// has a deterministic stand-in for the race (a real one hits the window about once in a thousand runs).
/// </summary>
[Trait("Category", "Unit")]
public class JobFactRulesStaleReadTests
{
    private const uint CallerVersion = 5;

    private static readonly Job _theJob = new() { Id = Guid.NewGuid(), Version = CallerVersion, ContractAmount = 1000m };

    private static IJobRepository Repository(uint currentVersion)
    {
        var repository = Substitute.For<IJobRepository>();
        repository.GetByIdAsync(_theJob.Id, Arg.Any<CancellationToken>()).Returns(_theJob);
        repository.GetCurrentVersionAsync(_theJob.Id, Arg.Any<CancellationToken>()).Returns(currentVersion);
        return repository;
    }

    private static async Task<Exception?> RunAsync(Func<Task> act) => await Record.ExceptionAsync(act);

    // ---- RecordInvoice: the invoice number is already used (F-2)

    private static Task<Exception?> RecordInvoiceWithUsedNumberAsync(uint currentVersion)
    {
        var item = new PlanItem { Id = Guid.NewGuid(), JobId = _theJob.Id, Name = "Tek", Amount = 1000m };
        var repository = Repository(currentVersion);
        repository.GetPlanItemAsync(_theJob.Id, item.Id, Arg.Any<CancellationToken>()).Returns(item);
        repository.HasActiveInvoiceAsync(item.Id, Arg.Any<CancellationToken>()).Returns(false);
        repository.InvoiceNumberExistsAsync("FT-1", Arg.Any<CancellationToken>()).Returns(true);
        var calendar = Substitute.For<IOrganizationCalendar>();
        calendar.TodayAsync(Arg.Any<CancellationToken>()).Returns(new DateOnly(2026, 12, 8));
        var handler = new RecordInvoiceCommandHandler(repository, calendar, Substitute.For<ICurrentUser>(), new FakeTimeProvider(), new JobBusinessRules(), null!, null!);
        return RunAsync(() => handler.Handle(
            new RecordInvoiceCommand(_theJob.Id, item.Id, "FT-1", new DateOnly(2026, 12, 1), 1000m, CallerVersion),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task RecordInvoice_NumberUsed_JobMovedOn_Is409() =>
        (await RecordInvoiceWithUsedNumberAsync(CallerVersion + 1)).ShouldBeOfType<ConcurrencyConflictException>().Message.ShouldBe(JobsMessages.ConcurrencyConflict);

    [Fact]
    public async Task RecordInvoice_NumberUsed_CallerIsCurrent_Stays400() =>
        (await RecordInvoiceWithUsedNumberAsync(CallerVersion)).ShouldBeOfType<ValidationException>();

    // ---- RecordCollection: the invoice was cancelled

    private static Task<Exception?> RecordCollectionOnCancelledInvoiceAsync(uint currentVersion)
    {
        var invoice = new Invoice { Id = Guid.NewGuid(), JobId = _theJob.Id, Amount = 500m, CancelledAt = DateTimeOffset.UtcNow };
        var repository = Repository(currentVersion);
        repository.GetInvoiceAsync(_theJob.Id, invoice.Id, Arg.Any<CancellationToken>()).Returns(invoice);
        var handler = new RecordCollectionCommandHandler(repository, Substitute.For<IOrganizationCalendar>(), Substitute.For<ICurrentUser>(), new FakeTimeProvider(), new JobBusinessRules(), null!, null!);
        return RunAsync(() => handler.Handle(
            new RecordCollectionCommand(_theJob.Id, invoice.Id, new DateOnly(2026, 12, 2), 100m, null, CallerVersion),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task RecordCollection_InvoiceCancelled_JobMovedOn_Is409() =>
        (await RecordCollectionOnCancelledInvoiceAsync(CallerVersion + 1)).ShouldBeOfType<ConcurrencyConflictException>().Message.ShouldBe(JobsMessages.ConcurrencyConflict);

    [Fact]
    public async Task RecordCollection_InvoiceCancelled_CallerIsCurrent_Stays400() =>
        (await RecordCollectionOnCancelledInvoiceAsync(CallerVersion)).ShouldBeOfType<BusinessException>().Message.ShouldBe(JobsMessages.CollectionOnCancelledInvoice);

    // ---- CancelCollection: the collection is not found (computed from data that moved on)

    private static Task<Exception?> CancelMissingCollectionAsync(uint currentVersion)
    {
        var repository = Repository(currentVersion);
        var collectionId = Guid.NewGuid();
        repository.GetCollectionAsync(_theJob.Id, collectionId, Arg.Any<CancellationToken>()).Returns((Collection?)null);
        var handler = new CancelCollectionCommandHandler(repository, Substitute.For<ICurrentUser>(), new FakeTimeProvider(), new JobBusinessRules(), null!, null!);
        return RunAsync(() => handler.Handle(
            new CancelCollectionCommand(_theJob.Id, collectionId, "Hatalı giriş", CallerVersion),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CancelCollection_NotFound_JobMovedOn_Is409() =>
        (await CancelMissingCollectionAsync(CallerVersion + 1)).ShouldBeOfType<ConcurrencyConflictException>().Message.ShouldBe(JobsMessages.ConcurrencyConflict);

    [Fact]
    public async Task CancelCollection_NotFound_CallerIsCurrent_Stays404() =>
        (await CancelMissingCollectionAsync(CallerVersion)).ShouldBeOfType<NotFoundException>().Message.ShouldBe(JobsMessages.CollectionNotFound);

    // ---- CancelInvoice: the invoice has an active collection

    private static Task<Exception?> CancelInvoiceWithCollectionAsync(uint currentVersion)
    {
        var invoice = new Invoice { Id = Guid.NewGuid(), JobId = _theJob.Id, Amount = 500m };
        var repository = Repository(currentVersion);
        repository.GetInvoiceAsync(_theJob.Id, invoice.Id, Arg.Any<CancellationToken>()).Returns(invoice);
        repository.HasActiveCollectionAsync(invoice.Id, Arg.Any<CancellationToken>()).Returns(true);
        var handler = new CancelInvoiceCommandHandler(repository, Substitute.For<ICurrentUser>(), new FakeTimeProvider(), new JobBusinessRules(), null!, null!);
        return RunAsync(() => handler.Handle(
            new CancelInvoiceCommand(_theJob.Id, invoice.Id, "Hatalı fatura", CallerVersion),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CancelInvoice_HasActiveCollection_JobMovedOn_Is409() =>
        (await CancelInvoiceWithCollectionAsync(CallerVersion + 1)).ShouldBeOfType<ConcurrencyConflictException>().Message.ShouldBe(JobsMessages.ConcurrencyConflict);

    [Fact]
    public async Task CancelInvoice_HasActiveCollection_CallerIsCurrent_Stays400() =>
        (await CancelInvoiceWithCollectionAsync(CallerVersion)).ShouldBeOfType<BusinessException>().Message.ShouldBe(JobsMessages.InvoiceHasActiveCollection);

    // ---- SavePlan: the plan names an item the stored plan no longer has

    private static Task<Exception?> SavePlanWithUnknownItemAsync(uint currentVersion)
    {
        var repository = Repository(currentVersion);
        repository.GetPlanItemsAsync(_theJob.Id, Arg.Any<CancellationToken>()).Returns(new List<PlanItem>());
        repository.GetInvoicedItemsAsync(_theJob.Id, Arg.Any<CancellationToken>()).Returns(new List<InvoicedItem>());
        var handler = new SavePlanCommandHandler(repository, new FakeTimeProvider(), new JobBusinessRules(), null!, null!);
        var items = new List<PlanItemInput> { new(Guid.NewGuid(), "Tek", "milestone", new DateOnly(2026, 12, 20), 1000m) };
        return RunAsync(() => handler.Handle(new SavePlanCommand(_theJob.Id, items, CallerVersion), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SavePlan_UnknownItem_JobMovedOn_Is409() =>
        (await SavePlanWithUnknownItemAsync(CallerVersion + 1)).ShouldBeOfType<ConcurrencyConflictException>().Message.ShouldBe(JobsMessages.ConcurrencyConflict);

    [Fact]
    public async Task SavePlan_UnknownItem_CallerIsCurrent_Stays400() =>
        (await SavePlanWithUnknownItemAsync(CallerVersion)).ShouldBeOfType<BusinessException>().Message.ShouldBe(JobsMessages.PlanItemNotFound);

    // ---- The helper itself

    [Fact]
    public async Task Helper_NothingFails_ReturnsTheValueWithoutTheExtraQuery()
    {
        var repository = Repository(CallerVersion + 1);

        var value = await new JobBusinessRules().RunFactRulesAsync(repository, _theJob.Id, CallerVersion, () => Task.FromResult(42), TestContext.Current.CancellationToken);

        value.ShouldBe(42);
        await repository.DidNotReceive().GetCurrentVersionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Helper_RuleFails_CallerIsCurrent_RethrowsTheOriginalException()
    {
        var original = new BusinessException("kural");
        var error = await RunAsync(() => new JobBusinessRules().RunFactRulesAsync<int>(
            Repository(CallerVersion), _theJob.Id, CallerVersion, () => throw original, TestContext.Current.CancellationToken));

        error.ShouldBeSameAs(original);
    }

    [Fact]
    public async Task Helper_RuleFails_JobMovedOn_Is409()
    {
        var error = await RunAsync(() => new JobBusinessRules().RunFactRulesAsync<int>(
            Repository(CallerVersion + 1), _theJob.Id, CallerVersion, () => throw new NotFoundException("yok"), TestContext.Current.CancellationToken));

        error.ShouldBeOfType<ConcurrencyConflictException>();
    }

    [Fact]
    public async Task Helper_RuleFails_JobIsGone_IsTreatedAsMovedOn409()
    {
        var repository = Substitute.For<IJobRepository>();
        repository.GetCurrentVersionAsync(_theJob.Id, Arg.Any<CancellationToken>()).Returns((uint?)null);

        var error = await RunAsync(() => new JobBusinessRules().RunFactRulesAsync<int>(
            repository, _theJob.Id, CallerVersion, () => throw new BusinessException("kural"), TestContext.Current.CancellationToken));

        error.ShouldBeOfType<ConcurrencyConflictException>();
    }

    [Fact]
    public async Task Helper_UnrelatedException_PropagatesWithoutTheExtraQuery()
    {
        var repository = Repository(CallerVersion + 1);

        var error = await RunAsync(() => new JobBusinessRules().RunFactRulesAsync<int>(
            repository, _theJob.Id, CallerVersion, () => throw new InvalidOperationException("boom"), TestContext.Current.CancellationToken));

        error.ShouldBeOfType<InvalidOperationException>();
        await repository.DidNotReceive().GetCurrentVersionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
}
