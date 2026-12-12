namespace CompanyScorecard.WebAPI.Security;

public static class ScorecardClaimTypes
{
    /// <summary>The user's organization — the only source of the current tenant.</summary>
    public const string OrganizationId = "org_id";

    /// <summary>The user's access version at sign-in: every change of role or status adds 1 and ends the older tokens (spec 0012, plan R2).</summary>
    public const string AccessVersion = "av";
}
