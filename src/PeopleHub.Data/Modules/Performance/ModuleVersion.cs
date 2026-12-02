using Microsoft.EntityFrameworkCore.ChangeTracking;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;

namespace PeopleHub.Data.Modules.Performance;

/// <summary>Turns the provider-specific concurrency token into an opaque string and checks caller-supplied versions.</summary>
internal static class ModuleVersion
{
    public static string Format(EntityEntry entry) => entry.GetVersionToken() switch
    {
        byte[] bytes => Convert.ToHexString(bytes),
        null => string.Empty,
        object other => Convert.ToString(other, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty,
    };

    public static void EnsureMatches(EntityEntry entry, string? expected, string entityName, Guid id)
    {
        if (string.IsNullOrWhiteSpace(expected))
        {
            return;
        }
        if (!string.Equals(Format(entry), expected.Trim().Trim('"'), StringComparison.OrdinalIgnoreCase))
        {
            throw new PerformanceVersionConflictException(entityName, id);
        }
    }
}
