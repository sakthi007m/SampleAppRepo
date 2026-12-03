using Microsoft.AspNetCore.Authorization;
using PeopleHub.Data.Modules.Identity;
using PeopleHub.Data.Providers;

namespace PeopleHub.Api.Auth;

/// <summary>A route requires one permission code from PermissionCatalog, e.g. "leave.approve".</summary>
public sealed class PermissionRequirement : IAuthorizationRequirement
{
    public PermissionRequirement(string permissionCode) => PermissionCode = permissionCode;

    public string PermissionCode { get; }
}

/// <summary>
/// Resolves the caller's granted permissions (via IPermissionResolver, which is cached) from the
/// role/tenant claims on the token and succeeds iff the required code is among them. Replaces the
/// old RequireRole(...) policies, which checked the role name directly.
/// </summary>
public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    private readonly IPermissionResolver _permissions;

    public PermissionAuthorizationHandler(IPermissionResolver permissions) => _permissions = permissions;

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var roleIdClaim = context.User.FindFirst(RoleIdClaimType)?.Value;
        var tenantIdClaim = context.User.FindFirst(HttpCurrentTenantService.TenantClaimType)?.Value;
        if (!Guid.TryParse(roleIdClaim, out var roleId) || !Guid.TryParse(tenantIdClaim, out var tenantId))
        {
            return; // no role/tenant on the token; requirement not met
        }

        var granted = await _permissions.GetPermissionsAsync(tenantId, roleId);
        if (granted.Contains(requirement.PermissionCode))
        {
            context.Succeed(requirement);
        }
    }

    public const string RoleIdClaimType = "role_id";
}
