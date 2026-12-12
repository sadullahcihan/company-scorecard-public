using System.Reflection;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Application.Tests.TestDoubles;
using CompanyScorecard.Domain.Common;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-9 at the application and persistence level (the database triggers are proven in the integration tests).</summary>
[Trait("Category", "Unit")]
public class AppendOnlyTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
    private readonly string _databaseName = Guid.NewGuid().ToString("N");
    private readonly Guid _organization = Guid.NewGuid();
    private readonly Guid _user = Guid.NewGuid();

    public static TheoryData<string> AppendOnlyTypes() => new("QuoteRevision", "EventLog");

    [Fact]
    public void AC9_AppendOnlyMarker_IsOnExactlyRevisionsAndEventLog()
    {
        typeof(Quote).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IAppendOnly).IsAssignableFrom(t))
            .ShouldBe([typeof(QuoteRevision), typeof(EventLog)], ignoreOrder: true);
    }

    [Fact]
    public void AC14_JobEventLog_OffersNoUpdateOrDelete()
    {
        // Job events live in the same append-only log: neither its repository contract nor its implementation can change or remove one.
        foreach (var type in new[] { typeof(IEventLogRepository), typeof(CompanyScorecard.Persistence.Repositories.EventLogRepository) })
        {
            var names = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Select(m => m.Name).ToList();
            names.ShouldNotBeEmpty();
            names.ShouldAllBe(name => name.StartsWith("Add", StringComparison.Ordinal) || name.StartsWith("Get", StringComparison.Ordinal), type.Name);
        }
    }

    [Fact]
    public async Task Context_RefusesEditAndDeleteOfFacts_ExceptTheOneCancellation()
    {
        Guid invoiceId;
        await using (var seed = CreateContext())
        {
            var invoice = new Invoice
            {
                OrganizationId = _organization,
                JobId = Guid.NewGuid(),
                PlanItemId = Guid.NewGuid(),
                Number = "FT-1",
                Amount = 100m,
                InvoiceDate = new DateOnly(2026, 11, 1),
                DueDate = new DateOnly(2026, 12, 1),
                PaymentTermDays = 30,
                CreatedByUserId = _user,
            };
            seed.Invoices.Add(invoice);
            await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
            invoiceId = invoice.Id;
        }

        await using (var edit = CreateContext())
        {
            (await edit.Invoices.SingleAsync(i => i.Id == invoiceId, TestContext.Current.CancellationToken)).Amount = 1m;
            await Should.ThrowAsync<InvalidOperationException>(() => edit.SaveChangesAsync(TestContext.Current.CancellationToken));
        }

        await using (var delete = CreateContext())
        {
            delete.Invoices.Remove(await delete.Invoices.SingleAsync(i => i.Id == invoiceId, TestContext.Current.CancellationToken));
            await Should.ThrowAsync<InvalidOperationException>(() => delete.SaveChangesAsync(TestContext.Current.CancellationToken));
        }

        await using (var cancel = CreateContext())
        {
            var invoice = await cancel.Invoices.SingleAsync(i => i.Id == invoiceId, TestContext.Current.CancellationToken);
            invoice.CancelledAt = _now;
            invoice.CancelledByUserId = _user;
            invoice.CancelReason = "Hatalı";
            await cancel.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        // Once cancelled, nothing changes any more — not even the reason.
        await using (var again = CreateContext())
        {
            (await again.Invoices.SingleAsync(i => i.Id == invoiceId, TestContext.Current.CancellationToken)).CancelReason = "Başka neden";
            await Should.ThrowAsync<InvalidOperationException>(() => again.SaveChangesAsync(TestContext.Current.CancellationToken));
        }
    }

    [Theory]
    [MemberData(nameof(AppendOnlyTypes))]
    public async Task AC9_Context_RefusesChangedAppendOnlyEntries(string type)
    {
        var id = await InsertAsync(type);
        await using var context = CreateContext();

        var entity = await FindAsync(context, type, id);
        if (entity is QuoteRevision revision)
        {
            revision.Amount = 1m;
        }
        else if (entity is EventLog log)
        {
            log.Detail = "tampered";
        }

        await Should.ThrowAsync<InvalidOperationException>(() => context.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [MemberData(nameof(AppendOnlyTypes))]
    public async Task AC9_Context_RefusesDeletedAppendOnlyEntries(string type)
    {
        var id = await InsertAsync(type);
        await using var context = CreateContext();

        context.Remove((await FindAsync(context, type, id))!);

        await Should.ThrowAsync<InvalidOperationException>(() => context.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AC9_Context_StillInsertsAppendOnlyEntries()
    {
        var id = await InsertAsync("EventLog");

        await using var context = CreateContext();
        (await context.EventLogs.AnyAsync(e => e.Id == id, TestContext.Current.CancellationToken)).ShouldBeTrue();
    }

    [Fact]
    public void AC9_EventLogRepository_OffersNoUpdateOrDelete()
    {
        var forbidden = new[] { "Update", "Remove", "Delete", "Edit", "Modify", "Clear", "Truncate" };

        // The whole event log contract, and every revision method of the quote contract.
        var eventLogMethods = typeof(IEventLogRepository).GetMethods(BindingFlags.Public | BindingFlags.Instance).Select(m => m.Name);
        var revisionMethods = typeof(IQuoteRepository).GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Select(m => m.Name)
            .Where(name => name.Contains("Revision", StringComparison.Ordinal));

        eventLogMethods.ShouldNotBeEmpty();
        revisionMethods.ShouldNotBeEmpty();
        foreach (var name in eventLogMethods.Concat(revisionMethods))
        {
            forbidden.ShouldNotContain(word => name.Contains(word, StringComparison.Ordinal), $"{name} must be add or read only.");
        }
    }

    private async Task<Guid> InsertAsync(string type)
    {
        await using var context = CreateContext();
        var quoteId = Guid.NewGuid();
        Guid id;
        if (type == "QuoteRevision")
        {
            var revision = new QuoteRevision { QuoteId = quoteId, Number = 0, Amount = 10m, CreatedByUserId = _user };
            context.QuoteRevisions.Add(revision);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            id = revision.Id;
        }
        else
        {
            var log = new EventLog { EntityType = "Quote", EntityId = quoteId, Event = nameof(QuoteEventType.Created), ActorUserId = _user };
            context.EventLogs.Add(log);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            id = log.Id;
        }

        return id;
    }

    private static async Task<object?> FindAsync(ScorecardDbContext context, string type, Guid id) =>
        type == "QuoteRevision"
            ? await context.QuoteRevisions.SingleAsync(r => r.Id == id, TestContext.Current.CancellationToken)
            : await context.EventLogs.SingleAsync(e => e.Id == id, TestContext.Current.CancellationToken);

    private ScorecardDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ScorecardDbContext>().UseInMemoryDatabase(_databaseName).Options;
        return new ScorecardDbContext(options, new TestCurrentUser(_organization, Role.Sales, _user), new FakeTimeProvider(_now));
    }
}
