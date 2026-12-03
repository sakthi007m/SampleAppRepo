using PeopleHub.Api.Auth;

namespace PeopleHub.Api.Middleware;

/// <summary>
/// Defense in depth for multi-tenancy: once a request is authenticated, its JWT must carry a
/// tenant_id claim (login always issues one), so a missing claim means a forged or malformed
/// token, not a normal anonymous/dev-mode request. Runs after UseAuthentication (so claims are
/// populated) and before UseAuthorization. When Auth:Enabled=false, or the request isn't
/// authenticated, or the route doesn't need a tenant (login, tenant signup, health, swagger),
/// this is a no-op - PeopleHubDbContext's query filter already fails closed into a consistent
/// "no tenant" bucket for everything else.
/// </summary>
public sealed class TenantResolutionMiddleware
{
    private readonly RequestDelegate _next;

    public TenantResolutionMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        bool authenticated = context.User.Identity?.IsAuthenticated == true;
        bool hasTenantClaim = Guid.TryParse(
            context.User.FindFirst(HttpCurrentTenantService.TenantClaimType)?.Value, out _);

        if (authenticated && !hasTenantClaim)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(new
            {
                type = "https://datatracker.ietf.org/doc/html/rfc7807",
                title = "Missing tenant",
                status = 400,
                detail = "The access token is authenticated but carries no tenant_id claim.",
            });
            return;
        }

        await _next(context);
    }
}
