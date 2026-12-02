using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using PeopleHub.Data.Providers;

namespace PeopleHub.Data.Migrations.Postgres;

/// <summary>Used by `dotnet ef` at design time. Reads PEOPLEHUB_CONNECTION; never hardcodes a password.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<PeopleHubDbContext>
{
    public const string ConnectionEnvironmentVariable = "PEOPLEHUB_CONNECTION";

    public PeopleHubDbContext CreateDbContext(string[] args)
    {
        string? connectionString = Environment.GetEnvironmentVariable(ConnectionEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Set the {ConnectionEnvironmentVariable} environment variable to a Postgres connection string before running dotnet ef.");
        }

        var optionsBuilder = new DbContextOptionsBuilder<PeopleHubDbContext>();
        DependencyInjection.ConfigurePeopleHubOptions(optionsBuilder, DatabaseProvider.Postgres, connectionString);
        return new PeopleHubDbContext(optionsBuilder.Options);
    }
}
