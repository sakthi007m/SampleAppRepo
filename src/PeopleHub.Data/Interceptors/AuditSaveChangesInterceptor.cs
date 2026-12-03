using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Interceptors;

/// <summary>
/// Adds one AuditLog row per Added/Modified/Deleted entity to the same SaveChanges unit of work, so the audit
/// rows commit or roll back together with the data. AuditLog and Notification are never audited, nor are
/// Tenant/Permission (GlobalEntity - not tenant-scoped, so there is no TenantId to stamp the audit row with;
/// see BuildRow). The row_version concurrency token and UpdatedAt are left out of the values; sensitive
/// properties are redacted.
/// </summary>
public sealed class AuditSaveChangesInterceptor : SaveChangesInterceptor
{
    public const string RedactedValue = "***";

    private static readonly string[] SensitiveNameFragments =
    {
        "password", "passwd", "secret", "token", "apikey", "bank", "iban", "routing", "ssn", "taxid", "creditcard",
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };

    // Audit rows added per context, so a failed save can detach them and a retry does not duplicate them.
    private readonly ConditionalWeakTable<DbContext, List<AuditLog>> _pending = new();
    private readonly ICurrentActor _actor;

    public AuditSaveChangesInterceptor(ICurrentActor actor)
    {
        _actor = actor ?? throw new ArgumentNullException(nameof(actor));
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        AddAuditRows(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        AddAuditRows(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Forget(eventData.Context);
        return result;
    }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        Forget(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        DetachPending(eventData.Context);
    }

    public override Task SaveChangesFailedAsync(
        DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        DetachPending(eventData.Context);
        return Task.CompletedTask;
    }

    private void AddAuditRows(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        // A previous failed attempt already detached its rows; clear any leftovers defensively.
        DetachPending(context);

        List<EntityEntry> changed = context.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Where(e => e.Entity is not AuditLog and not Notification and not Tenant and not Permission)
            .ToList();
        if (changed.Count == 0)
        {
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        Guid? actorId = _actor.ActorId;
        var rows = new List<AuditLog>();

        foreach (EntityEntry entry in changed)
        {
            AuditLog? row = BuildRow(entry, actorId, now);
            if (row is not null)
            {
                rows.Add(row);
            }
        }

        if (rows.Count == 0)
        {
            return;
        }

        context.Set<AuditLog>().AddRange(rows);
        _pending.Remove(context);
        _pending.Add(context, rows);
    }

    private static AuditLog? BuildRow(EntityEntry entry, Guid? actorId, DateTimeOffset now)
    {
        string? entityId = GetEntityId(entry);
        if (entityId is null)
        {
            return null;
        }

        Dictionary<string, object?>? oldValues = null;
        Dictionary<string, object?>? newValues = null;
        string action;

        switch (entry.State)
        {
            case EntityState.Added:
                action = "Insert";
                newValues = Snapshot(entry, p => p.CurrentValue);
                break;
            case EntityState.Deleted:
                action = "Delete";
                oldValues = Snapshot(entry, p => p.OriginalValue);
                break;
            default:
                action = "Update";
                oldValues = new Dictionary<string, object?>();
                newValues = new Dictionary<string, object?>();
                foreach (PropertyEntry property in Auditable(entry).Where(p => p.IsModified))
                {
                    string name = property.Metadata.Name;
                    if (Equals(property.OriginalValue, property.CurrentValue))
                    {
                        continue;
                    }
                    bool redact = IsSensitiveProperty(name);
                    oldValues[name] = redact ? RedactedValue : property.OriginalValue;
                    newValues[name] = redact ? RedactedValue : property.CurrentValue;
                }
                if (newValues.Count == 0)
                {
                    return null;
                }
                break;
        }

        return new AuditLog
        {
            // The audited entity is already tenant-stamped by the time it's Added (PeopleHubDbContext.
            // ApplyAuditTimestamps runs before SaveChanges triggers this interceptor), so the audit row
            // borrows it directly rather than reading the ambient tenant a second time.
            TenantId = (entry.Entity as Entity)?.TenantId ?? Guid.Empty,
            ActorId = actorId,
            EntityName = entry.Metadata.ClrType.Name,
            EntityId = entityId,
            Action = action,
            OldValues = oldValues is null ? null : JsonSerializer.Serialize(oldValues, JsonOptions),
            NewValues = newValues is null ? null : JsonSerializer.Serialize(newValues, JsonOptions),
            CreatedAt = now,
        };
    }

    private static IEnumerable<PropertyEntry> Auditable(EntityEntry entry) =>
        entry.Properties.Where(p =>
            !p.Metadata.IsShadowProperty()
            && !p.Metadata.IsConcurrencyToken
            && p.Metadata.Name != nameof(AuditableEntity.UpdatedAt));

    private static Dictionary<string, object?> Snapshot(EntityEntry entry, Func<PropertyEntry, object?> read)
    {
        var values = new Dictionary<string, object?>();
        foreach (PropertyEntry property in Auditable(entry))
        {
            string name = property.Metadata.Name;
            values[name] = IsSensitiveProperty(name) ? RedactedValue : read(property);
        }
        return values;
    }

    private static string? GetEntityId(EntityEntry entry)
    {
        var key = entry.Metadata.FindPrimaryKey();
        if (key is null)
        {
            return null;
        }
        return string.Join(",", key.Properties.Select(p =>
            Convert.ToString(entry.Property(p.Name).CurrentValue, System.Globalization.CultureInfo.InvariantCulture)));
    }

    public static bool IsSensitiveProperty(string propertyName)
    {
        foreach (string fragment in SensitiveNameFragments)
        {
            if (propertyName.Contains(fragment, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private void Forget(DbContext? context)
    {
        if (context is not null)
        {
            _pending.Remove(context);
        }
    }

    private void DetachPending(DbContext? context)
    {
        if (context is null || !_pending.TryGetValue(context, out List<AuditLog>? rows))
        {
            return;
        }
        foreach (AuditLog row in rows)
        {
            var entry = context.ChangeTracker.Entries<AuditLog>().FirstOrDefault(e => ReferenceEquals(e.Entity, row));
            if (entry is not null)
            {
                entry.State = EntityState.Detached;
            }
        }
        _pending.Remove(context);
    }
}
