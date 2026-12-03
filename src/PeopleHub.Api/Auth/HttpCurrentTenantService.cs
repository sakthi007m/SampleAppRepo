using PeopleHub.Data.Providers;

namespace PeopleHub.Api.Auth;

/// <summary>
/// Resolves the tenant from the current HTTP request: the JWT "tenant_id" claim once
/// authenticated, or the X-Tenant-Id header for routes reached before authentication (login,
/// tenant signup) or when Auth:Enabled=false. Null outside a request or when neither is present.
/// </summary>
public sealed class HttpCurrentTenantService : ICurrentTenantService
{
    public const string TenantClaimType = "tenant_id";
    public const string TenantHeaderName = "X-Tenant-Id";

    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpCurrentTenantService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? TenantId
    {
        get
        {
            var http = _httpContextAccessor.HttpContext;
            if (http is null)
            {
                return null;
            }

            var claimValue = http.User.FindFirst(TenantClaimType)?.Value;
            if (Guid.TryParse(claimValue, out var fromClaim))
            {
                return fromClaim;
            }

            if (http.Request.Headers.TryGetValue(TenantHeaderName, out var headerValues)
                && Guid.TryParse(headerValues.ToString(), out var fromHeader))
            {
                return fromHeader;
            }

            return null;
        }
    }
}
