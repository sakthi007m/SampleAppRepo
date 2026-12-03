namespace PeopleHub.Data.Providers;

/// <summary>
/// Resolves which tenant the current operation belongs to. Implementations are resolved from the
/// root provider (registered as a singleton, like ICurrentActor) and must read ambient state (for
/// example IHttpContextAccessor) at call time rather than capturing scoped services, since
/// PeopleHubDbContext is pooled.
/// </summary>
public interface ICurrentTenantService
{
    /// <summary>The resolved tenant, or null when none could be resolved (no request, no claim,
    /// no header). PeopleHubDbContext treats null as a fixed "no tenant" bucket (Guid.Empty)
    /// rather than disabling the filter, so an unresolved tenant fails closed, not open.</summary>
    Guid? TenantId { get; }
}

/// <summary>Default outside a web request (design-time tooling, tests constructing the context
/// directly): no tenant resolved.</summary>
public sealed class NullCurrentTenantService : ICurrentTenantService
{
    public static readonly NullCurrentTenantService Instance = new();

    public Guid? TenantId => null;
}
