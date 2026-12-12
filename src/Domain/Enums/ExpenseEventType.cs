namespace CompanyScorecard.Domain.Enums;

/// <summary>What an event log entry about an expense or an expense category records (BR-14, spec 0010 requirement 10).</summary>
public enum ExpenseEventType
{
    ExpenseCreated = 1,
    ExpenseUpdated = 2,
    ExpensePaid = 3,
    ExpenseDeleted = 4,
    CategoryAdded = 5,
    CategoryRenamed = 6,
    CategoryDeleted = 7,
}
