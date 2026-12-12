using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Domain.Rules;

/// <summary>An active invoice with the sum of its active collections.</summary>
public readonly record struct InvoiceFact(decimal Amount, decimal Collected, DateOnly DueDate)
{
    public decimal Remaining => Amount - Collected;
}

/// <summary>Requirements 4, 10 and 13 as pure rules on decimals (no floating point anywhere, requirement 9).</summary>
public static class JobFigures
{
    /// <summary>Faturalanan: the sum of the active invoices.</summary>
    public static decimal Invoiced(IEnumerable<InvoiceFact> invoices) => invoices.Sum(i => i.Amount);

    /// <summary>Tahsil edilen: the sum of the active collections.</summary>
    public static decimal Collected(IEnumerable<InvoiceFact> invoices) => invoices.Sum(i => i.Collected);

    /// <summary>Kalan = Sözleşme − Tahsil edilen: what is still to come in, invoiced or not.</summary>
    public static decimal Remaining(decimal contractAmount, decimal collected) => contractAmount - collected;

    /// <summary>Geciken: the remaining amounts of the overdue invoices.</summary>
    public static decimal OverdueAmount(IEnumerable<InvoiceFact> invoices, DateOnly today) =>
        invoices.Where(i => Overdue.IsOverdue(i.DueDate, i.Remaining, today)).Sum(i => i.Remaining);

    /// <summary>Contract minus plan: positive = short ("eksik"), negative = over ("fazla"), zero = a valid plan.</summary>
    public static decimal PlanDifference(decimal contractAmount, decimal planAmount) => contractAmount - planAmount;

    /// <summary>ACTIVE while the plan is missing, differs from the contract or has an item not fully collected.</summary>
    public static JobStatus StatusOf(decimal contractAmount, bool hasPlan, decimal planAmount, IEnumerable<PlanItemState> itemStates) =>
        hasPlan && planAmount == contractAmount && itemStates.All(state => state == PlanItemState.Collected)
            ? JobStatus.Completed
            : JobStatus.Active;
}
