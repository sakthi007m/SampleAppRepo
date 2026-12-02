namespace PeopleHub.Data.Entities;

/// <summary>Base entity: client-generated Guid key and a creation timestamp (UTC).</summary>
public abstract class Entity
{
    // net8 has no Guid.CreateVersion7, so keys are generated client-side with NewGuid.
    public Guid Id { get; set; } = Guid.NewGuid();

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Entity with CreatedAt/UpdatedAt maintained by PeopleHubDbContext.SaveChanges.</summary>
public abstract class AuditableEntity : Entity
{
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Entity with optimistic concurrency via the PostgreSQL xmin system column.</summary>
public interface IVersioned
{
    uint Version { get; set; }
}
