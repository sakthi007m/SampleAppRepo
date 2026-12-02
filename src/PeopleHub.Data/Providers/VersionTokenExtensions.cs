using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Providers;

/// <summary>Hides the concurrency-token difference: Postgres xmin (Version) vs SQL Server rowversion (shadow RowVersion).</summary>
public static class VersionTokenExtensions
{
    public const string SqlServerRowVersionProperty = "RowVersion";

    /// <summary>Current concurrency token value (uint on Postgres, byte[] on SQL Server).</summary>
    public static object? GetVersionToken<T>(this EntityEntry<T> entry) where T : class, IVersioned
        => GetVersionToken((EntityEntry)entry);

    public static object? GetVersionToken(this EntityEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.Property(TokenPropertyName(entry)).CurrentValue;
    }

    /// <summary>Sets the original token so the next UPDATE/DELETE is checked against it.</summary>
    public static void SetOriginalVersionToken<T>(this EntityEntry<T> entry, object? token) where T : class, IVersioned
        => SetOriginalVersionToken((EntityEntry)entry, token);

    public static void SetOriginalVersionToken(this EntityEntry entry, object? token)
    {
        ArgumentNullException.ThrowIfNull(entry);
        entry.Property(TokenPropertyName(entry)).OriginalValue = token;
    }

    private static string TokenPropertyName(EntityEntry entry)
    {
        if (entry.Entity is not IVersioned)
        {
            throw new ArgumentException($"Entity type '{entry.Metadata.Name}' does not implement IVersioned.", nameof(entry));
        }
        return entry.Context.Database.IsSqlServer() ? SqlServerRowVersionProperty : nameof(IVersioned.Version);
    }
}
