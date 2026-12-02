using PeopleHub.Data.Interceptors;

namespace PeopleHub.Api.Auth;

/// <summary>Attributes changes to the employee_id claim of the current HTTP request; null outside a request or when absent.</summary>
public sealed class HttpCurrentActor : ICurrentActor
{
    public const string EmployeeIdClaimType = "employee_id";

    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpCurrentActor(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? ActorId
    {
        get
        {
            var value = _httpContextAccessor.HttpContext?.User.FindFirst(EmployeeIdClaimType)?.Value;
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }
}
