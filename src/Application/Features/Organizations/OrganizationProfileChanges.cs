using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Features.Organizations;

/// <summary>One changed profile field: the event it is recorded as and the old and new value (spec 0011, requirement 7).</summary>
public sealed record OrganizationProfileChange(OrganizationEventType Event, object Old, object New);

/// <summary>Pure change detection: which of the two editable fields differ. No change → no entries (and so no event and no save).</summary>
public static class OrganizationProfileChanges
{
    public static IReadOnlyList<OrganizationProfileChange> Detect(string oldName, int oldMonth, string newName, int newMonth)
    {
        var changes = new List<OrganizationProfileChange>(2);
        if (!string.Equals(oldName, newName, StringComparison.Ordinal))
        {
            changes.Add(new OrganizationProfileChange(OrganizationEventType.NameChanged, oldName, newName));
        }

        if (oldMonth != newMonth)
        {
            changes.Add(new OrganizationProfileChange(OrganizationEventType.FiscalYearStartChanged, oldMonth, newMonth));
        }

        return changes;
    }
}
