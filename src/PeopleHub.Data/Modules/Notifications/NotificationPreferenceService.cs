using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Notifications;

/// <summary>Delivery switches for one notification type (or type prefix such as "expense."; "*" is the default).</summary>
public sealed record NotificationPreferenceDto(string Type, bool InAppEnabled, bool EmailEnabled, bool PushEnabled);

public interface INotificationPreferenceService
{
    /// <summary>The employee's stored preferences, ordered by type. Employees without any get an empty list.</summary>
    Task<IReadOnlyList<NotificationPreferenceDto>> ListAsync(Guid employeeId, CancellationToken cancellationToken = default);

    /// <summary>Creates or replaces the preference for the type. The employee must exist.</summary>
    Task<NotificationPreferenceDto> UpsertAsync(Guid employeeId, NotificationPreferenceDto preference, CancellationToken cancellationToken = default);

    /// <summary>
    /// Effective switches for a concrete notification type: the longest stored prefix wins, then "*",
    /// then the built-in default (in-app on, email and push off).
    /// </summary>
    Task<NotificationPreferenceDto> ResolveAsync(Guid employeeId, string notificationType, CancellationToken cancellationToken = default);
}

public sealed class NotificationPreferenceService : INotificationPreferenceService
{
    public const string DefaultType = "*";
    private const int MaxTypeLength = 100;

    private readonly PeopleHubDbContext _db;

    public NotificationPreferenceService(PeopleHubDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<NotificationPreferenceDto>> ListAsync(Guid employeeId, CancellationToken cancellationToken = default)
    {
        List<NotificationPreference> rows = await _db.NotificationPreferences.AsNoTracking()
            .Where(p => p.EmployeeId == employeeId)
            .OrderBy(p => p.Type)
            .ToListAsync(cancellationToken);
        return rows.Select(ToDto).ToList();
    }

    public async Task<NotificationPreferenceDto> UpsertAsync(Guid employeeId, NotificationPreferenceDto preference, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preference);
        string type = (preference.Type ?? string.Empty).Trim();
        if (type.Length == 0 || type.Length > MaxTypeLength)
        {
            throw new InvalidNotificationException($"Preference type is required and may be at most {MaxTypeLength} characters.");
        }
        if (!await _db.Employees.AnyAsync(e => e.Id == employeeId, cancellationToken))
        {
            throw new EntityNotFoundException(nameof(Employee), employeeId);
        }

        // A concurrent first insert for the same type loses on the unique index; the second pass then updates that row.
        for (int attempt = 0; ; attempt++)
        {
            NotificationPreference? row = await _db.NotificationPreferences
                .FirstOrDefaultAsync(p => p.EmployeeId == employeeId && p.Type == type, cancellationToken);
            if (row is null)
            {
                row = new NotificationPreference { EmployeeId = employeeId, Type = type };
                _db.NotificationPreferences.Add(row);
            }
            row.InAppEnabled = preference.InAppEnabled;
            row.EmailEnabled = preference.EmailEnabled;
            row.PushEnabled = preference.PushEnabled;
            try
            {
                await _db.SaveChangesAsync(cancellationToken);
                return ToDto(row);
            }
            catch (DbUpdateException ex) when (attempt == 0 && DbErrorClassifier.IsUniqueViolation(ex))
            {
                _db.ChangeTracker.Clear();
            }
        }
    }

    public async Task<NotificationPreferenceDto> ResolveAsync(Guid employeeId, string notificationType, CancellationToken cancellationToken = default)
    {
        List<NotificationPreference> rows = await _db.NotificationPreferences.AsNoTracking()
            .Where(p => p.EmployeeId == employeeId)
            .ToListAsync(cancellationToken);

        NotificationPreference? match = rows
            .Where(p => p.Type != DefaultType && notificationType.StartsWith(p.Type, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(p => p.Type.Length)
            .FirstOrDefault()
            ?? rows.FirstOrDefault(p => p.Type == DefaultType);

        return match is null
            ? new NotificationPreferenceDto(DefaultType, InAppEnabled: true, EmailEnabled: false, PushEnabled: false)
            : ToDto(match);
    }

    private static NotificationPreferenceDto ToDto(NotificationPreference p) =>
        new(p.Type, p.InAppEnabled, p.EmailEnabled, p.PushEnabled);
}
