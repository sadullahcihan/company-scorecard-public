namespace CompanyScorecard.Application.Features.Expenses;

/// <summary>One category's row of the single grouped query that feeds the totals (plan 0010, Risks: Money).</summary>
public sealed record ExpenseCategoryGroup(
    Guid CategoryId,
    string Name,
    int Count,
    decimal Amount,
    decimal Paid,
    decimal ToPay,
    decimal OverdueAmount,
    int OverdueCount);

public sealed record ExpenseCategoryTotal(Guid CategoryId, string Name, int Count, decimal Amount);

/// <summary>The headline figures of the list (spec 0010, requirement 6); every amount is a <c>decimal</c> sum of the group rows.</summary>
public sealed record ExpenseTotals(
    int Count,
    decimal Total,
    decimal Paid,
    decimal ToPay,
    decimal OverdueAmount,
    int OverdueCount,
    IReadOnlyList<ExpenseCategoryTotal> ByCategory)
{
    public static readonly ExpenseTotals Empty = new(0, 0m, 0m, 0m, 0m, 0, []);

    /// <summary>
    /// Adds the group rows in <c>decimal</c>: one query, one snapshot of the data, so paid + to-pay = total and the
    /// category amounts add up to the total by construction. Never <c>double</c> (docs/conventions.md, Data rules).
    /// The category rows keep the order of the groups the caller passes.
    /// </summary>
    public static ExpenseTotals Combine(IEnumerable<ExpenseCategoryGroup> groups)
    {
        var count = 0;
        var total = 0m;
        var paid = 0m;
        var toPay = 0m;
        var overdueAmount = 0m;
        var overdueCount = 0;
        var byCategory = new List<ExpenseCategoryTotal>();
        foreach (var group in groups)
        {
            count += group.Count;
            total += group.Amount;
            paid += group.Paid;
            toPay += group.ToPay;
            overdueAmount += group.OverdueAmount;
            overdueCount += group.OverdueCount;
            byCategory.Add(new ExpenseCategoryTotal(group.CategoryId, group.Name, group.Count, group.Amount));
        }

        return new ExpenseTotals(count, total, paid, toPay, overdueAmount, overdueCount, byCategory);
    }
}
