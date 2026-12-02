using System.Text.Json;

namespace PeopleHub.Data.Modules.Notifications;

/// <summary>
/// Builds the JSON payload for a notification and drops keys that look like confidential payroll data,
/// so salary figures never end up in a table that every notification reader can see.
/// </summary>
public static class NotificationPayloadSanitizer
{
    private static readonly string[] ConfidentialKeyFragments =
    {
        "salary", "payroll", "payslip", "gross", "netpay", "netsalary", "basepay", "tax", "deduction",
        "allowance", "bonus", "compensation", "wage", "ctc",
    };

    public sealed record Result(string? Json, IReadOnlyList<string> RemovedKeys);

    public static bool IsConfidentialKey(string key)
    {
        string normalized = key.Replace("_", string.Empty).Replace("-", string.Empty);
        return ConfidentialKeyFragments.Any(f => normalized.Contains(f, StringComparison.OrdinalIgnoreCase));
    }

    public static Result Sanitize(IReadOnlyDictionary<string, object?>? payload)
    {
        if (payload is null || payload.Count == 0)
        {
            return new Result(null, Array.Empty<string>());
        }

        var kept = new SortedDictionary<string, object?>(StringComparer.Ordinal);
        var removed = new List<string>();
        foreach ((string key, object? value) in payload)
        {
            if (string.IsNullOrWhiteSpace(key) || IsConfidentialKey(key))
            {
                removed.Add(key);
                continue;
            }
            kept[key] = value switch
            {
                null or string or bool or int or long or decimal or double => value,
                _ => value.ToString(),
            };
        }

        string? json = kept.Count == 0 ? null : JsonSerializer.Serialize(kept);
        return new Result(json, removed);
    }
}
