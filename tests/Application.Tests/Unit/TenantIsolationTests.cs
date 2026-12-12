using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Tests.TestDoubles;
using CompanyScorecard.Domain.Common;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Persistence.Contexts;
using CompanyScorecard.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>
/// AC-4 at the persistence level: the global tenant filter and insert stamping, on EF Core's in-memory
/// provider (fast profile). The same behavior through HTTP and PostgreSQL is proven by the integration tests.
/// </summary>
[Trait("Category", "Unit")]
public class TenantIsolationTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
    private readonly string _databaseName = Guid.NewGuid().ToString("N");
    private readonly Guid _organizationA = Guid.NewGuid();
    private readonly Guid _organizationB = Guid.NewGuid();

    [Fact]
    public void AC4_EveryTenantOwnedEntity_HasTheTenantQueryFilter()
    {
        var options = new DbContextOptionsBuilder<ScorecardDbContext>().UseNpgsql("Host=unit-test-no-connection").Options;
        using var context = new ScorecardDbContext(options, TestCurrentUser.Anonymous, TimeProvider.System);

        var tenantOwned = context.Model.GetEntityTypes().Where(e => typeof(ITenantOwned).IsAssignableFrom(e.ClrType)).ToList();

        tenantOwned.Select(e => e.ClrType).ShouldBe(
            [
                typeof(Customer), typeof(User), typeof(Quote), typeof(QuoteRevision), typeof(EventLog), typeof(QuoteNumberCounter),
                typeof(Job), typeof(PlanItem), typeof(Invoice), typeof(Collection), typeof(JobNumberCounter),
                typeof(Expense), typeof(ExpenseCategory), typeof(TargetYear), typeof(Target),
            ],
            ignoreOrder: true);
        tenantOwned.ShouldAllBe(e => e.GetDeclaredQueryFilters().Count > 0);
        tenantOwned.ShouldAllBe(e => e.GetDeclaredQueryFilters().All(f => f.Expression != null && f.Expression.ToString().Contains(nameof(ITenantOwned.OrganizationId), StringComparison.Ordinal)));
    }

    [Fact]
    public async Task AC4_TenantFilter_ListsOnlyTheCurrentOrganizationsCustomers()
    {
        var (_, _) = await SeedTwoOrganizationsAsync();
        await using var context = CreateContext(new TestCurrentUser(_organizationA, Role.Owner));

        var page = await new CustomerRepository(context).GetListAsync(0, 100, TestContext.Current.CancellationToken);

        page.Items.ShouldNotBeEmpty();
        page.Items.ShouldAllBe(c => c.OrganizationId == _organizationA);
        page.Count.ShouldBe(2);
    }

    [Fact]
    public async Task AC4_TenantFilter_HidesAnotherOrganizationsCustomerById()
    {
        var (_, customerOfB) = await SeedTwoOrganizationsAsync();
        await using var context = CreateContext(new TestCurrentUser(_organizationA, Role.Owner));

        var found = await new CustomerRepository(context).GetByIdAsync(customerOfB, TestContext.Current.CancellationToken);

        found.ShouldBeNull();
    }

    [Fact]
    public async Task AC4_NoSignedInUser_SeesNoTenantData()
    {
        await SeedTwoOrganizationsAsync();
        await using var context = CreateContext(TestCurrentUser.Anonymous);

        (await context.Customers.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(0);
        (await context.Users.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(0);
    }

    [Fact]
    public async Task AC4_Insert_StampsTheTokenOrganization_IgnoringASuppliedOne()
    {
        await SeedTwoOrganizationsAsync();
        await using (var context = CreateContext(new TestCurrentUser(_organizationA, Role.Owner)))
        {
            context.Customers.Add(new Customer { Title = "Sızma Denemesi", OrganizationId = _organizationB });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var check = CreateContext(TestCurrentUser.Anonymous);
        var saved = await check.Customers.IgnoreQueryFilters().SingleAsync(c => c.Title == "Sızma Denemesi", TestContext.Current.CancellationToken);
        saved.OrganizationId.ShouldBe(_organizationA);
        saved.CreatedAt.ShouldBe(_now);
    }

    [Fact]
    public async Task AC4_Update_CannotMoveARecordToAnotherOrganization()
    {
        var (customerOfA, _) = await SeedTwoOrganizationsAsync();
        await using var context = CreateContext(new TestCurrentUser(_organizationA, Role.Owner));
        var customer = await context.Customers.SingleAsync(c => c.Id == customerOfA, TestContext.Current.CancellationToken);

        customer.OrganizationId = _organizationB;

        await Should.ThrowAsync<InvalidOperationException>(() => context.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AC4_InsertWithoutAnyOrganization_IsRefused()
    {
        await using var context = CreateContext(TestCurrentUser.Anonymous);
        context.Customers.Add(new Customer { Title = "Sahipsiz" });

        await Should.ThrowAsync<InvalidOperationException>(() => context.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    private async Task<(Guid CustomerOfA, Guid CustomerOfB)> SeedTwoOrganizationsAsync()
    {
        await using var context = CreateContext(TestCurrentUser.Anonymous);
        context.Organizations.AddRange(
            new Organization { Id = _organizationA, Name = "A" },
            new Organization { Id = _organizationB, Name = "B" });
        var customerOfA = new Customer { OrganizationId = _organizationA, Title = "A-1" };
        var customerOfB = new Customer { OrganizationId = _organizationB, Title = "B-1" };
        context.Customers.AddRange(
            customerOfA,
            new Customer { OrganizationId = _organizationA, Title = "A-2" },
            customerOfB,
            new Customer { OrganizationId = _organizationB, Title = "B-2" });
        context.Users.Add(new User { OrganizationId = _organizationB, Email = "b@b.test", FullName = "B", Role = Role.Owner });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return (customerOfA.Id, customerOfB.Id);
    }

    private ScorecardDbContext CreateContext(ICurrentUser currentUser)
    {
        var options = new DbContextOptionsBuilder<ScorecardDbContext>().UseInMemoryDatabase(_databaseName).Options;
        return new ScorecardDbContext(options, currentUser, new FakeTimeProvider(_now));
    }
}
