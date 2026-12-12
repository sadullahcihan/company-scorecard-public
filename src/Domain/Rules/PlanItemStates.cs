using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Domain.Rules;

/// <summary>Requirement 5 as a pure rule over decimals: the state of an item from its active invoice and active collections.</summary>
public static class PlanItemStates
{
    /// <param name="activeInvoiceAmount">The amount of the item's active invoice; null when it has none.</param>
    /// <param name="collected">The sum of the active collections of that invoice.</param>
    public static PlanItemState StateOf(decimal? activeInvoiceAmount, decimal collected)
    {
        if (activeInvoiceAmount is not { } invoiced)
        {
            return PlanItemState.Planned;
        }

        if (collected <= 0m)
        {
            return PlanItemState.Invoiced;
        }

        return collected < invoiced ? PlanItemState.PartiallyCollected : PlanItemState.Collected;
    }
}
