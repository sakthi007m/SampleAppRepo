namespace PeopleHub.Data.Providers;

/// <summary>Relational database provider PeopleHub.Data can run on.</summary>
public enum DatabaseProvider
{
    Postgres = 0,
    SqlServer = 1,
}

/// <summary>Provider selection read from configuration (e.g. PeopleHub:Database:Provider).</summary>
public sealed class PeopleHubDatabaseOptions
{
    public string? Provider { get; set; }

    public string? ConnectionString { get; set; }

    /// <summary>Parses <see cref="Provider"/> case-insensitively. Unset/blank means Postgres; unknown values throw.</summary>
    public DatabaseProvider ResolveProvider() => Parse(Provider);

    public static DatabaseProvider Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return DatabaseProvider.Postgres;
        }

        string normalized = value.Trim();
        if (int.TryParse(normalized, out _)
            || !Enum.TryParse(normalized, ignoreCase: true, out DatabaseProvider provider)
            || !Enum.IsDefined(provider))
        {
            throw new ArgumentException(
                $"Unknown database provider '{value}'. Supported values: {string.Join(", ", Enum.GetNames<DatabaseProvider>())}.",
                nameof(value));
        }

        return provider;
    }
}
