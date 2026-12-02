using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using PeopleHub.Data;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;
using Xunit;

namespace PeopleHub.IntegrationTests;

/// <summary>Fact that is skipped unless PEOPLEHUB_TEST_PROVIDER selects SQL Server.</summary>
public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        string? p = Environment.GetEnvironmentVariable(DatabaseFixture.ProviderEnvironmentVariable);
        if (PeopleHubDatabaseOptions.Parse(p) != DatabaseProvider.SqlServer)
        {
            Skip = "SQL Server only: set PEOPLEHUB_TEST_PROVIDER=SqlServer.";
        }
    }
}

/// <summary>Offline checks (no database needed) that both provider models describe the same schema.</summary>
public sealed class ProviderParityTests
{
    private static IRelationalModel BuildModel(DatabaseProvider provider)
    {
        // Dummy connection strings: the model is built without ever connecting.
        string cs = provider == DatabaseProvider.SqlServer
            ? "Server=offline;Database=offline;User Id=x;Password=x;TrustServerCertificate=true"
            : "Host=offline;Database=offline;Username=x;Password=x";
        var builder = new DbContextOptionsBuilder<PeopleHubDbContext>();
        DependencyInjection.ConfigurePeopleHubOptions(builder, provider, cs);
        using var db = new PeopleHubDbContext(builder.Options);
        return db.GetService<IDesignTimeModel>().Model.GetRelationalModel();
    }

    // Concurrency token column is intentionally provider specific (Postgres xmin vs SQL Server row_version).
    private static readonly HashSet<string> TokenColumns = new(StringComparer.Ordinal) { "xmin", "row_version" };

    private static SortedDictionary<string, SortedSet<string>> Shape(IRelationalModel model) =>
        new(model.Tables.ToDictionary(
            t => t.Name,
            t => new SortedSet<string>(
                t.Columns.Select(c => c.Name).Where(n => !TokenColumns.Contains(n)),
                StringComparer.Ordinal)));

    [Fact]
    public void Postgres_And_SqlServer_Models_HaveSameTablesAndColumns()
    {
        var pg = Shape(BuildModel(DatabaseProvider.Postgres));
        var sql = Shape(BuildModel(DatabaseProvider.SqlServer));

        pg.Should().NotBeEmpty();
        sql.Keys.Should().BeEquivalentTo(pg.Keys, "both providers must map the same tables");
        foreach (var (table, columns) in pg)
        {
            sql[table].Should().BeEquivalentTo(columns, $"table '{table}' must have the same columns on both providers");
        }
    }

    [Fact]
    public void EveryVersionedTable_HasOneTokenColumnPerProvider()
    {
        foreach ((DatabaseProvider provider, string column) in new[]
                 { (DatabaseProvider.Postgres, "xmin"), (DatabaseProvider.SqlServer, "row_version") })
        {
            var model = BuildModel(provider);
            var versioned = model.Tables.Where(t => t.EntityTypeMappings.Any(m => typeof(IVersioned).IsAssignableFrom(m.TypeBase.ClrType)));
            versioned.Should().NotBeEmpty();
            foreach (var table in versioned)
            {
                table.Columns.Select(c => c.Name).Should().Contain(column, $"{provider}: {table.Name}");
            }
        }
    }
}

/// <summary>SQL Server specific behaviour; skipped on other providers.</summary>
public sealed class SqlServerSpecificTests : DatabaseTestBase
{
    private readonly TestData _data;

    public SqlServerSpecificTests(DatabaseFixture fixture) : base(fixture) => _data = new TestData(fixture);

    [SqlServerFact]
    public async Task RowVersion_StaleToken_ThrowsConcurrencyConflict()
    {
        var emp = await _data.AddEmployeeAsync();
        var type = await _data.AddLeaveTypeAsync();
        var seeded = await _data.AddBalanceAsync(emp.Id, type.Id, 2025, 10m);

        await using var a = NewContext();
        await using var b = NewContext();
        var ea = await a.LeaveBalances.SingleAsync(x => x.Id == seeded.Id);
        var eb = await b.LeaveBalances.SingleAsync(x => x.Id == seeded.Id);

        var tokenBefore = (byte[])a.Entry(ea).GetVersionToken()!;
        tokenBefore.Should().HaveCount(8, "SQL Server rowversion is 8 bytes");

        ea.Balance -= 3m;
        await a.SaveChangesAsync();
        ((byte[])a.Entry(ea).GetVersionToken()!).Should().NotEqual(tokenBefore, "an UPDATE must bump the rowversion");

        eb.Balance -= 4m;
        var act = () => b.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();

        // Explicitly forcing a stale original token also conflicts.
        await using var c = NewContext();
        var ec = await c.LeaveBalances.SingleAsync(x => x.Id == seeded.Id);
        c.Entry(ec).SetOriginalVersionToken(tokenBefore);
        ec.Balance = 1m;
        var stale = () => c.SaveChangesAsync();
        await stale.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    [SqlServerFact]
    public async Task FilteredUniqueIndex_OpenAssetAssignment_EnforcedOnlyWhileOpen()
    {
        var emp = await _data.AddEmployeeAsync();
        var asset = await _data.AddAssetAsync();
        Guid firstId;
        await using (var db = NewContext())
        {
            var first = new AssetAssignment { AssetId = asset.Id, EmployeeId = emp.Id, AssignedAt = DateTimeOffset.UtcNow };
            db.AssetAssignments.Add(first);
            await db.SaveChangesAsync();
            firstId = first.Id;
        }

        await using (var db = NewContext())
        {
            db.AssetAssignments.Add(new AssetAssignment { AssetId = asset.Id, EmployeeId = emp.Id, AssignedAt = DateTimeOffset.UtcNow });
            var act = () => db.SaveChangesAsync();
            var ex = await act.Should().ThrowAsync<DbUpdateException>();
            AssertDbError(ex.Which, DbErrorKind.UniqueViolation);
            DbErrorClassifier.IsUniqueViolationOf(ex.Which, "ux_asset_assignments_asset_open").Should().BeTrue();
        }

        // Closing the first assignment frees the filtered index slot.
        await using (var db = NewContext())
        {
            var first = await db.AssetAssignments.SingleAsync(x => x.Id == firstId);
            first.ReturnedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
            db.AssetAssignments.Add(new AssetAssignment { AssetId = asset.Id, EmployeeId = emp.Id, AssignedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
    }

    [SqlServerFact]
    public async Task FilteredUniqueIndex_PayrollPeriod_IgnoresCancelledRuns()
    {
        var start = new DateOnly(2025, 1, 1);
        var end = new DateOnly(2025, 1, 31);

        await using (var db = NewContext())
        {
            db.PayrollRuns.Add(new PayrollRun { PeriodStart = start, PeriodEnd = end, Status = PayrollRunStatus.Cancelled });
            db.PayrollRuns.Add(new PayrollRun { PeriodStart = start, PeriodEnd = end, Status = PayrollRunStatus.Draft });
            await db.SaveChangesAsync(); // cancelled + one active coexist
        }

        await using (var db = NewContext())
        {
            db.PayrollRuns.Add(new PayrollRun { PeriodStart = start, PeriodEnd = end, Status = PayrollRunStatus.Draft });
            var act = () => db.SaveChangesAsync();
            var ex = await act.Should().ThrowAsync<DbUpdateException>();
            AssertDbError(ex.Which, DbErrorKind.UniqueViolation);
            DbErrorClassifier.IsUniqueViolationOf(ex.Which, "ux_payroll_runs_period_active").Should().BeTrue();
        }
    }

    [SqlServerFact]
    public async Task DateTimeOffset_RoundTrips_WithinTolerance()
    {
        var processed = new DateTimeOffset(2025, 6, 15, 10, 30, 45, 123, TimeSpan.Zero).AddTicks(4567);
        Guid id;
        await using (var db = NewContext())
        {
            var run = new PayrollRun
            {
                PeriodStart = new DateOnly(2025, 6, 1), PeriodEnd = new DateOnly(2025, 6, 30), ProcessedAt = processed,
            };
            db.PayrollRuns.Add(run);
            await db.SaveChangesAsync();
            id = run.Id;
        }

        await using var verify = NewContext();
        var loaded = await verify.PayrollRuns.AsNoTracking().SingleAsync(x => x.Id == id);
        loaded.ProcessedAt.Should().NotBeNull();
        loaded.ProcessedAt!.Value.UtcDateTime.Should().BeCloseTo(processed.UtcDateTime, TimeSpan.FromMilliseconds(1));
        loaded.CreatedAt.UtcDateTime.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
    }
}
