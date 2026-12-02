using System.Data.Common;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PeopleHub.Data;
using PeopleHub.Data.Providers;
using Respawn;
using Testcontainers.MsSql;
using Testcontainers.PostgreSql;
using Xunit;

namespace PeopleHub.IntegrationTests;

/// <summary>
/// Shared real database for the provider named by PEOPLEHUB_TEST_PROVIDER (Postgres default | SqlServer):
/// Testcontainers postgres:16 / mssql 2022, or the isolated server named by PEOPLEHUB_TEST_CONNECTION.
/// Migrations are applied once; Respawn resets data between tests.
/// </summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    public const string ConnectionEnvironmentVariable = "PEOPLEHUB_TEST_CONNECTION";
    public const string ProviderEnvironmentVariable = "PEOPLEHUB_TEST_PROVIDER";

    private PostgreSqlContainer? _container;
    private MsSqlContainer? _msSqlContainer;
    private Respawner? _respawner;

    public DatabaseProvider Provider { get; } =
        PeopleHubDatabaseOptions.Parse(Environment.GetEnvironmentVariable(ProviderEnvironmentVariable));

    public bool IsSqlServer => Provider == DatabaseProvider.SqlServer;

    public string ConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        string? external = Environment.GetEnvironmentVariable(ConnectionEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(external))
        {
            ConnectionString = external;
        }
        else if (IsSqlServer)
        {
            _msSqlContainer = new MsSqlBuilder().WithImage("mcr.microsoft.com/mssql/server:2022-latest").Build();
            await _msSqlContainer.StartAsync();
            ConnectionString = _msSqlContainer.GetConnectionString();
        }
        else
        {
            _container = new PostgreSqlBuilder().WithImage("postgres:16").Build();
            await _container.StartAsync();
            ConnectionString = _container.GetConnectionString();
        }

        await using (PeopleHubDbContext db = CreateContext())
        {
            await db.Database.MigrateAsync();
        }

        await using DbConnection conn = OpenableConnection(ConnectionString);
        await conn.OpenAsync();
        _respawner = await Respawner.CreateAsync(conn, new RespawnerOptions
        {
            DbAdapter = IsSqlServer ? DbAdapter.SqlServer : DbAdapter.Postgres,
            SchemasToInclude = new[] { IsSqlServer ? "dbo" : "public" },
            TablesToIgnore = new Respawn.Graph.Table[] { "__EFMigrationsHistory" },
        });
    }

    private DbConnection OpenableConnection(string connectionString) =>
        IsSqlServer ? new SqlConnection(connectionString) : new NpgsqlConnection(connectionString);

    public PeopleHubDbContext CreateContext() => CreateContext(ConnectionString);

    public PeopleHubDbContext CreateContext(string connectionString)
    {
        var builder = new DbContextOptionsBuilder<PeopleHubDbContext>();
        DependencyInjection.ConfigurePeopleHubOptions(builder, Provider, connectionString);
        return new PeopleHubDbContext(builder.Options);
    }

    public async Task ResetAsync()
    {
        await using DbConnection conn = OpenableConnection(ConnectionString);
        await conn.OpenAsync();
        await _respawner!.ResetAsync(conn);
    }

    /// <summary>Creates an empty throwaway database next to the shared one; returns its connection string.</summary>
    public async Task<(string Name, string ConnectionString)> CreateScratchDatabaseAsync()
    {
        string name = "ph_scratch_" + Guid.NewGuid().ToString("N")[..12];
        await ExecuteAdminAsync(IsSqlServer ? $"CREATE DATABASE [{name}]" : $"CREATE DATABASE \"{name}\"");
        string cs;
        if (IsSqlServer)
        {
            cs = new SqlConnectionStringBuilder(ConnectionString) { InitialCatalog = name }.ConnectionString;
        }
        else
        {
            cs = new NpgsqlConnectionStringBuilder(ConnectionString) { Database = name }.ConnectionString;
        }
        return (name, cs);
    }

    public async Task DropScratchDatabaseAsync(string name)
    {
        if (IsSqlServer)
        {
            SqlConnection.ClearAllPools();
            await ExecuteAdminAsync(
                $"IF DB_ID(N'{name}') IS NOT NULL BEGIN ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}]; END");
        }
        else
        {
            NpgsqlConnection.ClearAllPools();
            await ExecuteAdminAsync($"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)");
        }
    }

    private async Task ExecuteAdminAsync(string sql)
    {
        await using DbConnection admin = OpenableConnection(ConnectionString);
        await admin.OpenAsync();
        await using DbCommand cmd = admin.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Provider-neutral assertion on the database error behind a failed save.</summary>
    public static void AssertDbError(Exception ex, DbErrorKind expected, string? because = null)
    {
        DbErrorKind actual = DbErrorClassifier.Classify(ex);
        if (expected is DbErrorKind.ForeignKeyViolation or DbErrorKind.CheckViolation
            && actual == DbErrorKind.ForeignKeyOrCheckViolation)
        {
            // SQL Server error 547 cannot tell FK from CHECK; both are acceptable there.
            return;
        }
        actual.Should().Be(expected, because ?? ("exception chain: " + ex));
    }

    public async Task DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
        if (_msSqlContainer is not null)
        {
            await _msSqlContainer.DisposeAsync();
        }
    }
}

[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<DatabaseFixture>
{
    public const string Name = "PeopleHub database";
}

/// <summary>Base class: resets the database before every test.</summary>
[Collection(DatabaseCollection.Name)]
public abstract class DatabaseTestBase : IAsyncLifetime
{
    protected DatabaseTestBase(DatabaseFixture fixture) => Fixture = fixture;

    protected DatabaseFixture Fixture { get; }

    public Task InitializeAsync() => Fixture.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    protected PeopleHubDbContext NewContext() => Fixture.CreateContext();

    protected static void AssertDbError(Exception ex, DbErrorKind expected) =>
        DatabaseFixture.AssertDbError(ex, expected);

    /// <summary>Skips (via early return) tests that only apply to one provider; returns true when skipped.</summary>
    protected bool NotOn(DatabaseProvider provider) => Fixture.Provider != provider;
}
