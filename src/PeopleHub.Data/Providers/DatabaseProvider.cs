namespace PeopleHub.Data.Providers;

/// <summary>Database connection settings read from configuration (e.g. PeopleHub:Database:ConnectionString).</summary>
public sealed class PeopleHubDatabaseOptions
{
    public string? ConnectionString { get; set; }
}
