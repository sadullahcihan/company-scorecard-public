using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Tests.TestDoubles;
using CompanyScorecard.Domain.Common;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-15 at the DbContext level: expenses and categories carry the tenant query filter and the insert stamping (fast profile).</summary>
[Trait("Category", "Unit")]
public class ExpenseTenantFilterTests
{
    private readonly string _databaseName = Guid.NewGuid().ToString("N");
    private readonly Guid _organizationA = Guid.NewGuid();
    private readonly Guid _organizationB = Guid.NewGuid();

    [Fact]
    public void AC15_ExpenseEntities_HaveTheTenantFilter()
    {
        using var context = CreateContext(TestCurrentUser.Anonymous);

        foreach (var type in new[] { typeof(Expense), typeof(ExpenseCategory) })
        {
            var entityType = context.Model.FindEntityType(type)!;
            var filters = entityType.GetDeclaredQueryFilters();
            filters.ShouldNotBeEmpty($"{type.Name} has no query filter");
            filters.ShouldAllBe(f => f.Expression != null && f.Expression.ToString().Contains(nameof(ITenantOwned.OrganizationId), StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task AC15_FilterShowsOnlyTheCurrentOrganizationsExpensesAndCategories()
    {
        await SeedAsync();

        await using var asA = CreateContext(new TestCurrentUser(_organizationA, Role.Owner));
        (await asA.Expenses.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(1);
        (await asA.Expenses.SingleAsync(TestContext.Current.CancellationToken)).OrganizationId.ShouldBe(_organizationA);
        (await asA.ExpenseCategories.Select(c => c.OrganizationId).Distinct().SingleAsync(TestContext.Current.CancellationToken)).ShouldBe(_organizationA);

        await using var anonymous = CreateContext(TestCurrentUser.Anonymous);
        (await anonymous.Expenses.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(0);
        (await anonymous.ExpenseCategories.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(0);
    }

    [Fact]
    public async Task AC15_InsertIsStampedWithTheTokenOrganization_WhateverTheCallerSupplied()
    {
        await using (var context = CreateContext(new TestCurrentUser(_organizationA, Role.Owner)))
        {
            context.ExpenseCategories.Add(new ExpenseCategory { OrganizationId = _organizationB, Name = "Kira" });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var asA = CreateContext(new TestCurrentUser(_organizationA, Role.Owner));
        (await asA.ExpenseCategories.SingleAsync(TestContext.Current.CancellationToken)).OrganizationId.ShouldBe(_organizationA);
    }

    private async Task SeedAsync()
    {
        await using var context = CreateContext(TestCurrentUser.Anonymous);
        foreach (var organizationId in new[] { _organizationA, _organizationB })
        {
            var category = new ExpenseCategory { Id = Guid.NewGuid(), OrganizationId = organizationId, Name = "Kira" };
            context.ExpenseCategories.Add(category);
            context.Expenses.Add(new Expense
            {
                Id = Guid.NewGuid(),
                OrganizationId = organizationId,
                CategoryId = category.Id,
                Amount = 100m,
                ExpenseDate = new DateOnly(2026, 12, 1),
                PaymentStatus = PaymentStatus.Paid,
                PaidOn = new DateOnly(2026, 12, 1),
                CreatedByUserId = Guid.NewGuid(),
            });
        }

        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private ScorecardDbContext CreateContext(ICurrentUser currentUser)
    {
        var options = new DbContextOptionsBuilder<ScorecardDbContext>().UseInMemoryDatabase(_databaseName).Options;
        return new ScorecardDbContext(options, currentUser, TimeProvider.System);
    }
}
