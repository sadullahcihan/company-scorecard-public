namespace CompanyScorecard.Domain.Common;

/// <summary>
/// A record that is inserted and never updated or deleted (BR-3 revisions, BR-14 event log). Persistence
/// enforces it twice: the DbContext refuses changed entries and database triggers refuse UPDATE,
/// DELETE and TRUNCATE.
/// </summary>
public interface IAppendOnly
{
}
