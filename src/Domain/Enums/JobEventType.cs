namespace CompanyScorecard.Domain.Enums;

/// <summary>What an event log entry about a job records (BR-14, spec 0009 requirement 16).</summary>
public enum JobEventType
{
    JobCreated = 1,
    PlanSaved = 2,
    InvoiceRecorded = 3,
    CollectionRecorded = 4,
    InvoiceCancelled = 5,
    CollectionCancelled = 6,
    PaymentTermChanged = 7,
}
