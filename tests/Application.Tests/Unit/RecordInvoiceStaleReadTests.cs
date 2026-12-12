using CompanyScorecard.Application.Common.Exceptions;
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
/// Spec 0009 requirement 15 (T-16), plan fix-2 M-1: when the item already has an active invoice, the answer depends on the job's
/// version read fresh; a job that moved on between the loaded version check and that read is a 409, never a 400 computed from
/// data the caller never saw. Deterministic stand-in for the race (a real one hits the window about once in a thousand runs).
/// </summary>
[Trait("Category", "Unit")]
public class RecordInvoiceStaleReadTests
{
    private const uint CallerVersion = 5;

    private static async Task<Exception?> RecordAsync(uint currentVersion)
    {
        var job = new Job { Id = Guid.NewGuid(), Version = CallerVersion };
        var item = new PlanItem { Id = Guid.NewGuid(), JobId = job.Id, Name = "Tek" };
        var repository = Substitute.For<IJobRepository>();
        repository.GetByIdAsync(job.Id, Arg.Any<CancellationToken>()).Returns(job);
        repository.GetPlanItemAsync(job.Id, item.Id, Arg.Any<CancellationToken>()).Returns(item);
        repository.HasActiveInvoiceAsync(item.Id, Arg.Any<CancellationToken>()).Returns(true); // the winner's invoice is visible
        repository.GetCurrentVersionAsync(job.Id, Arg.Any<CancellationToken>()).Returns(currentVersion);
        var handler = new RecordInvoiceCommandHandler(
            repository,
            Substitute.For<IOrganizationCalendar>(),
            Substitute.For<ICurrentUser>(),
            new FakeTimeProvider(),
            new JobBusinessRules(),
            null!,
            null!);

        return await Record.ExceptionAsync(() => handler.Handle(
            new RecordInvoiceCommand(job.Id, item.Id, "FT-1", new DateOnly(2026, 12, 1), 1000m, CallerVersion),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ItemAlreadyInvoiced_JobMovedOnSinceTheLoad_Is409()
    {
        var error = await RecordAsync(currentVersion: CallerVersion + 1);

        error.ShouldBeOfType<ConcurrencyConflictException>().Message.ShouldBe(JobsMessages.ConcurrencyConflict);
    }

    [Fact]
    public async Task ItemAlreadyInvoiced_CallerIsCurrent_StaysTheBusinessError400()
    {
        var error = await RecordAsync(currentVersion: CallerVersion);

        error.ShouldBeOfType<BusinessException>().Message.ShouldBe(JobsMessages.ItemAlreadyInvoiced("Tek"));
    }
}
