namespace PeopleHub.Api.Auth;

/// <summary>Role names carried in the JWT role claim.</summary>
public static class PeopleHubRoles
{
    public const string Admin = "Admin";
    public const string HR = "HR";
    public const string Manager = "Manager";
    public const string Employee = "Employee";
}

/// <summary>
/// Authorization policy names. Apply with RequireAuthorization(PeopleHubPolicies.X).
/// When Auth:Enabled=false every policy succeeds, so endpoints stay open.
/// </summary>
public static class PeopleHubPolicies
{
    /// <summary>Any signed-in user.</summary>
    public const string Authenticated = "Authenticated";

    /// <summary>Admin or HR.</summary>
    public const string HrOrAdmin = "HrOrAdmin";

    /// <summary>Manager, HR or Admin.</summary>
    public const string ManagerOrAbove = "ManagerOrAbove";

    /// <summary>Admin only.</summary>
    public const string AdminOnly = "AdminOnly";
}
