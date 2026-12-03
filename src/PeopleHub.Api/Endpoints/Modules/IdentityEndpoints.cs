using System.ComponentModel.DataAnnotations;
using PeopleHub.Api.Auth;
using PeopleHub.Data.Modules.Identity;

namespace PeopleHub.Api.Endpoints.Modules;

public sealed record CreateTenantHttpRequest(
    [property: Required] string? TenantName,
    [property: Required] string? TenantSlug,
    [property: Required, EmailAddress] string? AdminEmail,
    [property: Required, MinLength(8)] string? AdminPassword);

public sealed record CreateTenantHttpResponse(Guid TenantId, string TenantSlug, Guid AdminUserId);

public sealed record CreateUserHttpRequest(
    [property: Required, EmailAddress] string? Email,
    [property: Required, MinLength(8)] string? Password,
    [property: Required] string? RoleName,
    Guid? EmployeeId);

public sealed record UserAccountHttpResponse(Guid Id, string Email, string RoleName, Guid? EmployeeId, bool IsActive);

public sealed record RoleHttpResponse(Guid Id, string Name, bool IsSystemRole, IReadOnlyList<string> PermissionCodes);

public sealed record CreateRoleHttpRequest(
    [property: Required] string? Name,
    IReadOnlyList<string>? PermissionCodes);

public sealed record UpdateRoleHttpRequest(string? Name, IReadOnlyList<string>? PermissionCodes);

public sealed record UpdateUserRoleHttpRequest([property: Required] Guid? RoleId);

public sealed record PermissionHttpResponse(string Code, string? Description);

public sealed record MeHttpResponse(
    Guid UserId, Guid TenantId, Guid RoleId, string Role, Guid? EmployeeId, IReadOnlyList<string> Permissions);

public static class IdentityEndpoints
{
    public static WebApplication MapIdentityEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/tenants").WithTags("Identity");

        group.MapPost("/", async (CreateTenantHttpRequest request, IIdentityService identity, CancellationToken ct) =>
        {
            EndpointSupport.Validate(request);
            var result = await identity.CreateTenantAsync(
                new CreateTenantRequest(request.TenantName!, request.TenantSlug!, request.AdminEmail!, request.AdminPassword!),
                ct);
            return Results.Created(
                $"/api/tenants/{result.TenantId}",
                new CreateTenantHttpResponse(result.TenantId, result.TenantSlug, result.AdminUserId));
        })
        .AllowAnonymous()
        .WithSummary("Create a new tenant and its first Admin user")
        .Produces<CreateTenantHttpResponse>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{tenantId:guid}/users", async (
            Guid tenantId, CreateUserHttpRequest request, HttpContext http, IIdentityService identity, CancellationToken ct) =>
        {
            if (!TenantMatchesCaller(http, tenantId))
            {
                return Results.Problem(statusCode: StatusCodes.Status403Forbidden,
                    title: "Forbidden", detail: "You cannot manage users for a different tenant.");
            }

            EndpointSupport.Validate(request);
            var result = await identity.CreateUserAsync(
                tenantId,
                new CreateUserRequest(request.Email!, request.Password!, request.RoleName!, request.EmployeeId),
                ct);
            return Results.Created(
                $"/api/tenants/{tenantId}/users/{result.Id}",
                new UserAccountHttpResponse(result.Id, result.Email, result.RoleName, result.EmployeeId, result.IsActive));
        })
        .RequireAuthorization(PeopleHubPolicies.AdminOnly)
        .WithSummary("Create a user within a tenant (Admin only, same tenant as the caller)")
        .Produces<UserAccountHttpResponse>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPatch("/{tenantId:guid}/users/{userId:guid}/role", async (
            Guid tenantId, Guid userId, UpdateUserRoleHttpRequest request, HttpContext http, IIdentityService identity, CancellationToken ct) =>
        {
            if (!TenantMatchesCaller(http, tenantId))
            {
                return Results.Problem(statusCode: StatusCodes.Status403Forbidden,
                    title: "Forbidden", detail: "You cannot manage users for a different tenant.");
            }
            EndpointSupport.Validate(request);
            var result = await identity.UpdateUserRoleAsync(tenantId, userId, request.RoleId!.Value, ct);
            return Results.Ok(new UserAccountHttpResponse(result.Id, result.Email, result.RoleName, result.EmployeeId, result.IsActive));
        })
        .RequireAuthorization(PermissionCatalog.AdminUsers)
        .WithSummary("Reassign a user's role")
        .Produces<UserAccountHttpResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{tenantId:guid}/roles", async (Guid tenantId, HttpContext http, IIdentityService identity, CancellationToken ct) =>
        {
            if (!TenantMatchesCaller(http, tenantId))
            {
                return Results.Problem(statusCode: StatusCodes.Status403Forbidden,
                    title: "Forbidden", detail: "You cannot view roles for a different tenant.");
            }
            var roles = await identity.ListRolesAsync(tenantId, ct);
            return Results.Ok(roles.Select(r => new RoleHttpResponse(r.Id, r.Name, r.IsSystemRole, r.PermissionCodes)));
        })
        .RequireAuthorization(PermissionCatalog.AdminRoles)
        .WithSummary("List roles and their permission grants for a tenant")
        .Produces<IEnumerable<RoleHttpResponse>>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost("/{tenantId:guid}/roles", async (
            Guid tenantId, CreateRoleHttpRequest request, HttpContext http, IIdentityService identity, CancellationToken ct) =>
        {
            if (!TenantMatchesCaller(http, tenantId))
            {
                return Results.Problem(statusCode: StatusCodes.Status403Forbidden,
                    title: "Forbidden", detail: "You cannot manage roles for a different tenant.");
            }
            EndpointSupport.Validate(request);
            var result = await identity.CreateRoleAsync(
                tenantId, new CreateRoleRequest(request.Name!, request.PermissionCodes ?? Array.Empty<string>()), ct);
            return Results.Created(
                $"/api/tenants/{tenantId}/roles/{result.Id}",
                new RoleHttpResponse(result.Id, result.Name, result.IsSystemRole, result.PermissionCodes));
        })
        .RequireAuthorization(PermissionCatalog.AdminRoles)
        .WithSummary("Create a custom role")
        .Produces<RoleHttpResponse>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/{tenantId:guid}/roles/{roleId:guid}", async (
            Guid tenantId, Guid roleId, UpdateRoleHttpRequest request, HttpContext http, IIdentityService identity, CancellationToken ct) =>
        {
            if (!TenantMatchesCaller(http, tenantId))
            {
                return Results.Problem(statusCode: StatusCodes.Status403Forbidden,
                    title: "Forbidden", detail: "You cannot manage roles for a different tenant.");
            }
            var result = await identity.UpdateRoleAsync(
                tenantId, roleId, new UpdateRoleRequest(request.Name, request.PermissionCodes ?? Array.Empty<string>()), ct);
            return Results.Ok(new RoleHttpResponse(result.Id, result.Name, result.IsSystemRole, result.PermissionCodes));
        })
        .RequireAuthorization(PermissionCatalog.AdminRoles)
        .WithSummary("Rename a custom role and/or replace its permission grants")
        .Produces<RoleHttpResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapDelete("/{tenantId:guid}/roles/{roleId:guid}", async (
            Guid tenantId, Guid roleId, HttpContext http, IIdentityService identity, CancellationToken ct) =>
        {
            if (!TenantMatchesCaller(http, tenantId))
            {
                return Results.Problem(statusCode: StatusCodes.Status403Forbidden,
                    title: "Forbidden", detail: "You cannot manage roles for a different tenant.");
            }
            await identity.DeleteRoleAsync(tenantId, roleId, ct);
            return Results.NoContent();
        })
        .RequireAuthorization(PermissionCatalog.AdminRoles)
        .WithSummary("Delete a custom role")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapGet("/api/permissions", () => Results.Ok(
            PermissionCatalog.All.Select(p => new PermissionHttpResponse(p.Code, p.Description))))
        .WithTags("Identity")
        .RequireAuthorization(PeopleHubPolicies.Authenticated)
        .WithSummary("The global permission catalog")
        .Produces<IEnumerable<PermissionHttpResponse>>(StatusCodes.Status200OK);

        app.MapGet("/api/me", async (HttpContext http, IPermissionResolver permissions, CancellationToken ct) =>
        {
            var tenantIdClaim = http.User.FindFirst(HttpCurrentTenantService.TenantClaimType)?.Value;
            var roleIdClaim = http.User.FindFirst(PermissionAuthorizationHandler.RoleIdClaimType)?.Value;
            var employeeIdClaim = http.User.FindFirst("employee_id")?.Value;
            var roleName = http.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            var userIdClaim = http.User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;

            Guid.TryParse(tenantIdClaim, out var tenantId);
            Guid.TryParse(roleIdClaim, out var roleId);
            Guid.TryParse(employeeIdClaim, out var employeeIdParsed);
            Guid.TryParse(userIdClaim, out var userId);

            var granted = roleId != Guid.Empty
                ? await permissions.GetPermissionsAsync(tenantId, roleId, ct)
                : (IReadOnlySet<string>)new HashSet<string>();

            return Results.Ok(new MeHttpResponse(
                userId, tenantId, roleId, roleName ?? "Employee",
                employeeIdClaim is null ? null : employeeIdParsed, granted.ToArray()));
        })
        .WithTags("Identity")
        .RequireAuthorization(PeopleHubPolicies.Authenticated)
        .WithSummary("The current user's role and resolved permissions")
        .Produces<MeHttpResponse>(StatusCodes.Status200OK);

        return app;
    }

    /// <summary>When Auth:Enabled=false there is no tenant claim to check against, so the route
    /// tenant is trusted as-is (matches the existing open-dev-mode behaviour everywhere else).</summary>
    private static bool TenantMatchesCaller(HttpContext http, Guid routeTenantId)
    {
        var claim = http.User.FindFirst(HttpCurrentTenantService.TenantClaimType)?.Value;
        if (!Guid.TryParse(claim, out var callerTenantId))
        {
            return true;
        }
        return callerTenantId == routeTenantId;
    }
}
