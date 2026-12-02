using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;
using Xunit;

namespace PeopleHub.IntegrationTests;

/// <summary>Tier 1 defects: concurrency tokens, active-employee checks, cancellation audit, index cleanup.</summary>
public sealed class TierOneDefectTests : DatabaseTestBase
{
    private const int Year = 2025;
    private readonly TestData _data;

    public TierOneDefectTests(DatabaseFixture fixture) : base(fixture) => _data = new TestData(fixture);

    [Fact]
    public async Task Employee_Asset_LeaveRequest_StaleUpdate_ThrowsConcurrencyConflict()
    {
        var emp = await _data.AddEmployeeAsync();
        var type = await _data.AddLeaveTypeAsync();
        var request = await _data.AddLeaveRequestAsync(emp.Id, type.Id, Year, 1m);
        var asset = await _data.AddAssetAsync();

        await AssertStaleUpdateConflictsAsync(db => db.Employees, emp.Id, e => e.FirstName = "Changed");
        await AssertStaleUpdateConflictsAsync(db => db.Assets, asset.Id, a => a.Name = "Changed");
        await AssertStaleUpdateConflictsAsync(db => db.LeaveRequests, request.Id, r => r.Reason = "Changed");
    }

    private async Task AssertStaleUpdateConflictsAsync<T>(
        Func<PeopleHub.Data.PeopleHubDbContext, DbSet<T>> set, Guid id, Action<T> change)
        where T : AuditableEntity, IVersioned
    {
        await using var a = NewContext();
        await using var b = NewContext();
        T ea = await set(a).SingleAsync(x => x.Id == id);
        T eb = await set(b).SingleAsync(x => x.Id == id);

        change(ea);
        await a.SaveChangesAsync();

        change(eb);
        var act = () => b.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>(typeof(T).Name);
    }

    [Fact]
    public async Task Asset_Assign_UnknownEmployee_ThrowsNotFound()
    {
        var asset = await _data.AddAssetAsync();
        await using var db = NewContext();
        var act = () => new AssetService(db).AssignAsync(asset.Id, Guid.NewGuid());
        await act.Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task Asset_Assign_TerminatedEmployee_ThrowsNotActive_AndAssetStaysAvailable()
    {
        var emp = await _data.AddEmployeeAsync(status: EmployeeStatus.Terminated);
        var asset = await _data.AddAssetAsync();
        await using var db = NewContext();
        var act = () => new AssetService(db).AssignAsync(asset.Id, emp.Id);
        (await act.Should().ThrowAsync<EmployeeNotActiveException>()).Which.EmployeeId.Should().Be(emp.Id);

        await using var verify = NewContext();
        (await verify.Assets.AsNoTracking().SingleAsync(a => a.Id == asset.Id)).Status.Should().Be(AssetStatus.Available);
        (await verify.AssetAssignments.CountAsync(a => a.AssetId == asset.Id)).Should().Be(0);
    }

    [Fact]
    public async Task Leave_Approve_InactiveRequester_Throws_AndInactiveApprover_Throws()
    {
        var active = await _data.AddEmployeeAsync();
        var gone = await _data.AddEmployeeAsync(status: EmployeeStatus.Terminated);
        var type = await _data.AddLeaveTypeAsync();
        await _data.AddBalanceAsync(active.Id, type.Id, Year, 10m);
        await _data.AddBalanceAsync(gone.Id, type.Id, Year, 10m);
        var goneRequest = await _data.AddLeaveRequestAsync(gone.Id, type.Id, Year, 1m);
        var activeRequest = await _data.AddLeaveRequestAsync(active.Id, type.Id, Year, 1m);

        await using var db = NewContext();
        var svc = new LeaveService(db);
        await ((Func<Task>)(() => svc.ApproveAsync(goneRequest.Id, active.Id))).Should().ThrowAsync<EmployeeNotActiveException>();
        await ((Func<Task>)(() => svc.ApproveAsync(activeRequest.Id, gone.Id))).Should().ThrowAsync<EmployeeNotActiveException>();
        await ((Func<Task>)(() => svc.ApproveAsync(activeRequest.Id, Guid.NewGuid()))).Should().ThrowAsync<EntityNotFoundException>();

        await using var verify = NewContext();
        (await verify.LeaveRequests.AsNoTracking().SingleAsync(r => r.Id == activeRequest.Id)).Status
            .Should().Be(LeaveRequestStatus.Pending);
    }

    [Fact]
    public async Task Leave_Cancel_RecordsWhoAndWhen_AndRestoresBalance()
    {
        var emp = await _data.AddEmployeeAsync();
        var canceller = await _data.AddEmployeeAsync();
        var type = await _data.AddLeaveTypeAsync();
        await _data.AddBalanceAsync(emp.Id, type.Id, Year, 5m);
        var request = await _data.AddLeaveRequestAsync(emp.Id, type.Id, Year, 2m);

        await using var db = NewContext();
        var svc = new LeaveService(db);
        await svc.ApproveAsync(request.Id, canceller.Id);
        DateTimeOffset before = DateTimeOffset.UtcNow.AddSeconds(-1);
        await svc.CancelAsync(request.Id, canceller.Id);

        await using var verify = NewContext();
        var saved = await verify.LeaveRequests.AsNoTracking().SingleAsync(r => r.Id == request.Id);
        saved.Status.Should().Be(LeaveRequestStatus.Cancelled);
        saved.CancelledById.Should().Be(canceller.Id);
        saved.CancelledAt.Should().NotBeNull();
        saved.CancelledAt!.Value.Should().BeAfter(before);
        (await verify.LeaveBalances.AsNoTracking().SingleAsync(b => b.EmployeeId == emp.Id)).Balance.Should().Be(5m);
    }

    [Fact]
    public async Task Leave_Cancel_InactiveOrUnknownCanceller_Throws_AndRequestStaysPending()
    {
        var emp = await _data.AddEmployeeAsync();
        var gone = await _data.AddEmployeeAsync(status: EmployeeStatus.Terminated);
        var type = await _data.AddLeaveTypeAsync();
        await _data.AddBalanceAsync(emp.Id, type.Id, Year, 5m);
        var request = await _data.AddLeaveRequestAsync(emp.Id, type.Id, Year, 1m);

        await using var db = NewContext();
        var svc = new LeaveService(db);
        await ((Func<Task>)(() => svc.CancelAsync(request.Id, gone.Id))).Should().ThrowAsync<EmployeeNotActiveException>();
        await ((Func<Task>)(() => svc.CancelAsync(request.Id, Guid.NewGuid()))).Should().ThrowAsync<EntityNotFoundException>();

        await using var verify = NewContext();
        var saved = await verify.LeaveRequests.AsNoTracking().SingleAsync(r => r.Id == request.Id);
        saved.Status.Should().Be(LeaveRequestStatus.Pending);
        saved.CancelledAt.Should().BeNull();
    }

    [Fact]
    public async Task Leave_ConcurrentApproveAndCancel_SurfaceOnlyDomainExceptions()
    {
        var emp = await _data.AddEmployeeAsync();
        var type = await _data.AddLeaveTypeAsync();
        await _data.AddBalanceAsync(emp.Id, type.Id, Year, 10m);
        var request = await _data.AddLeaveRequestAsync(emp.Id, type.Id, Year, 3m);

        Task<Exception?> Run(Func<LeaveService, Task> op) => Task.Run(async () =>
        {
            await using var db = NewContext();
            try { await op(new LeaveService(db)); return (Exception?)null; }
            catch (Exception ex) { return ex; }
        });

        Exception?[] results = await Task.WhenAll(
            Run(s => s.ApproveAsync(request.Id, emp.Id)),
            Run(s => s.CancelAsync(request.Id, emp.Id)),
            Run(s => s.ApproveAsync(request.Id, emp.Id)));

        results.Where(e => e is not null).Should().AllBeAssignableTo<PeopleHubDomainException>();

        await using var verify = NewContext();
        var balance = await verify.LeaveBalances.AsNoTracking().SingleAsync(b => b.EmployeeId == emp.Id);
        var saved = await verify.LeaveRequests.AsNoTracking().SingleAsync(r => r.Id == request.Id);
        (balance.Balance + balance.Used).Should().Be(10m);
        balance.Used.Should().Be(saved.Status == LeaveRequestStatus.Approved ? 3m : 0m);
    }

    [Fact]
    public void PayrollRuns_HasNoPlainPeriodIndex_OnlyPartialUnique()
    {
        using var db = NewContext();
        var entity = db.Model.FindEntityType(typeof(PayrollRun))!;
        var periodIndexes = entity.GetIndexes()
            .Where(i => i.Properties.Select(p => p.Name).SequenceEqual(new[] { nameof(PayrollRun.PeriodStart), nameof(PayrollRun.PeriodEnd) }))
            .ToList();

        periodIndexes.Should().ContainSingle();
        periodIndexes[0].IsUnique.Should().BeTrue();
    }
}
