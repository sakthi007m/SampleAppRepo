using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;
using Xunit;

namespace PeopleHub.IntegrationTests;

/// <summary>SQL Server concurrency-token and filtered-index behaviour.</summary>
public sealed class SqlServerSpecificTests : DatabaseTestBase
{
    private readonly TestData _data;

    public SqlServerSpecificTests(DatabaseFixture fixture) : base(fixture) => _data = new TestData(fixture);

    [Fact]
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

    [Fact]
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

    [Fact]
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

    [Fact]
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
