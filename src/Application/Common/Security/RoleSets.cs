using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Common.Security;

/// <summary>Role lists for <c>ISecuredRequest.Roles</c> (docs/security.md, role table). A fresh array per call.</summary>
public static class RoleSets
{
    /// <summary>Every role, Viewer included — read-only requests.</summary>
    public static string[] Readers => [nameof(Role.Owner), nameof(Role.Sales), nameof(Role.Finance), nameof(Role.Viewer)];

    /// <summary>Customers are written by Owner and Sales; never by Viewer.</summary>
    public static string[] CustomerWriters => [nameof(Role.Owner), nameof(Role.Sales)];

    /// <summary>Quotes and revisions are written by Owner and Sales; Finance and Viewer only read (spec 0006, requirement 10).</summary>
    public static string[] QuoteWriters => [nameof(Role.Owner), nameof(Role.Sales)];

    /// <summary>Plans, invoices, collections, corrections and payment terms are written by Owner and Finance; Sales reads its own jobs, Viewer reads all (spec 0009, requirement 14).</summary>
    public static string[] JobWriters => [nameof(Role.Owner), nameof(Role.Finance)];

    /// <summary>Ayarlar (organization profile and user list) belongs to the Owner alone: the list holds users' e-mail addresses (spec 0011, requirement 10).</summary>
    public static string[] Owners => [nameof(Role.Owner)];

    /// <summary>Expenses and expense categories are written by Owner and Finance; Sales reads the expenses of its jobs, Viewer reads all (spec 0010, requirement 11). Separate from <see cref="JobWriters"/> so a change to one never widens the other.</summary>
    public static string[] ExpenseWriters => [nameof(Role.Owner), nameof(Role.Finance)];

    /// <summary>
    /// Who receives the Karne's Gelir − gider figures (spec 0015, requirement 7): an allow-list, so a role not named here — Sales, and any future
    /// role — gets no cash flow and its queries never run. Separate from <see cref="Readers"/>, which only decides who may open the Karne.
    /// </summary>
    public static string[] CashFlowReaders => [nameof(Role.Owner), nameof(Role.Finance), nameof(Role.Viewer)];

    /// <summary>
    /// Who reads the Hedefler screen and receives the Karne's target band (spec 0016, requirement 10): an allow-list, so a role not named
    /// here — Sales, and any future role — gets no target, no percentage and no Tahsil edilen through it. Separate from <see cref="CashFlowReaders"/>.
    /// </summary>
    public static string[] TargetReaders => [nameof(Role.Owner), nameof(Role.Finance), nameof(Role.Viewer)];

    /// <summary>Targets are written by the Owner alone (spec 0016, requirement 10); separate from <see cref="TargetReaders"/> and <see cref="Owners"/> so a change to one never widens the others.</summary>
    public static string[] TargetWriters => [nameof(Role.Owner)];
}
