namespace PeopleHub.Data.Entities;

/// <summary>
/// Base entity: client-generated Guid key, a creation timestamp (UTC), and the owning tenant.
/// TenantId is stamped automatically on insert from the ambient ICurrentTenantService
/// (PeopleHubDbContext.ApplyAuditTimestamps) unless the caller has already set it explicitly
/// (e.g. tenant bootstrap, which creates rows for a tenant before any request is scoped to it).
/// </summary>
public abstract class Entity
{
    // net8 has no Guid.CreateVersion7, so keys are generated client-side with NewGuid.
    public Guid Id { get; set; } = Guid.NewGuid();

    public DateTimeOffset CreatedAt { get; set; }

    public Guid TenantId { get; set; }
}

/// <summary>
/// Base for the handful of entities that are NOT tenant-scoped: <see cref="Tenant"/> itself (the
/// root every Entity.TenantId points at) and <see cref="Permission"/> (a global catalog shared by
/// every tenant).
/// </summary>
public abstract class GlobalEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Entity with CreatedAt/UpdatedAt maintained by PeopleHubDbContext.SaveChanges.</summary>
public abstract class AuditableEntity : Entity
{
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Marker for entities with optimistic concurrency via a SQL Server rowversion shadow property.</summary>
public interface IVersioned
{
}
