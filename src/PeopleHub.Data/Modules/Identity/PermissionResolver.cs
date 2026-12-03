using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace PeopleHub.Data.Modules.Identity;

/// <summary>
/// Resolves which permission codes a role currently grants. Backed by a short-lived cache so a
/// permission change made through the roles admin API takes effect within seconds rather than
/// requiring every signed-in user to log out and back in, without a database round trip on every
/// authorized request.
/// </summary>
public interface IPermissionResolver
{
    Task<IReadOnlySet<string>> GetPermissionsAsync(Guid tenantId, Guid roleId, CancellationToken ct = default);

    /// <summary>Call after any RolePermission write so the next check sees the change immediately
    /// instead of waiting out the cache TTL.</summary>
    void Invalidate(Guid tenantId, Guid roleId);
}

public sealed class PermissionResolver : IPermissionResolver
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

    private readonly PeopleHubDbContext _db;
    private readonly IMemoryCache _cache;

    public PermissionResolver(PeopleHubDbContext db, IMemoryCache cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task<IReadOnlySet<string>> GetPermissionsAsync(Guid tenantId, Guid roleId, CancellationToken ct = default)
    {
        string key = CacheKey(tenantId, roleId);
        if (_cache.TryGetValue(key, out IReadOnlySet<string>? cached) && cached is not null)
        {
            return cached;
        }

        var codes = await _db.RolePermissions
            .Where(rp => rp.TenantId == tenantId && rp.RoleId == roleId)
            .Join(_db.Permissions, rp => rp.PermissionId, p => p.Id, (rp, p) => p.Code)
            .ToListAsync(ct);

        var result = (IReadOnlySet<string>)new HashSet<string>(codes, StringComparer.Ordinal);
        _cache.Set(key, result, CacheDuration);
        return result;
    }

    public void Invalidate(Guid tenantId, Guid roleId) => _cache.Remove(CacheKey(tenantId, roleId));

    private static string CacheKey(Guid tenantId, Guid roleId) => $"permissions:{tenantId}:{roleId}";
}
