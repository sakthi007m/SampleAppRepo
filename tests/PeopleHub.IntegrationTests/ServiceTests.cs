using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;
using PeopleHub.Data;
using Xunit;
using Xunit.Abstractions;

namespace PeopleHub.IntegrationTests;

public sealed class LeaveTests : DatabaseTestBase
{
    private readonly TestData _data;
    private readonly ITestOutputHelper _out;
    private const int Year = 2025;

    public LeaveTests(DatabaseFixture fixture, ITestOutputHelper output) : base(fixture)
    {
        _data = new TestData(fixture);
        _out = output;
    }

    private async Task<(LeaveBalance, decimal)> BalanceAsync(Guid employeeId, Guid typeId)
    {
        await using var db = NewContext();
        var b = await db.LeaveBalances.AsNoTracking().SingleAsync(x => x.EmployeeId == employeeId && x.LeaveTypeId == typeId && x.Year == Year);
        return (b, b.Balance + b.Used);
    }

    [Fact]
    public async Task Approve_InsufficientBalance_ThrowsAndLeavesStateUnchanged()
    {
        var emp = await _data.AddEmployeeAsync();
        var type = await _data.AddLeaveTypeAsync();
        await _data.AddBalanceAsync(emp.Id, type.Id, Year, 1m, 4m);
        var req = await _data.AddLeaveRequestAsync(emp.Id, type.Id, Year, 2m);

        await using var db = NewContext();
        var act = () => new LeaveService(db).ApproveAsync(req.Id, emp.Id);
        var ex = await act.Should().ThrowAsync<InsufficientLeaveBalanceException>();
        ex.Which.Available.Should().Be(1m);
        ex.Which.Requested.Should().Be(2m);

        var (b, _) = await BalanceAsync(emp.Id, type.Id);
        b.Balance.Should().Be(1m);
        b.Used.Should().Be(4m);
        await using var verify = NewContext();
        (await verify.LeaveRequests.AsNoTracking().SingleAsync(r => r.Id == req.Id)).Status.Should().Be(LeaveRequestStatus.Pending);
    }

    [Fact]
    public async Task Approve_ExactBalance_Succeeds_BalanceZero()
    {
        var emp = await _data.AddEmployeeAsync();
        var type = await _data.AddLeaveTypeAsync();
        await _data.AddBalanceAsync(emp.Id, type.Id, Year, 2.5m);
        var req = await _data.AddLeaveRequestAsync(emp.Id, type.Id, Year, 2.5m);

        await using var db = NewContext();
        var result = await new LeaveService(db).ApproveAsync(req.Id, emp.Id);
        result.Status.Should().Be(LeaveRequestStatus.Approved);
        var (b, _) = await BalanceAsync(emp.Id, type.Id);
        b.Balance.Should().Be(0m);
        b.Used.Should().Be(2.5m);
    }

    [Fact]
    public async Task Approve_NonPending_Rejected_AndMissingEntitiesReported()
    {
        var emp = await _data.AddEmployeeAsync();
        var type = await _data.AddLeaveTypeAsync();
        await _data.AddBalanceAsync(emp.Id, type.Id, Year, 10m);
        var req = await _data.AddLeaveRequestAsync(emp.Id, type.Id, Year, 1m, LeaveRequestStatus.Rejected);

        await using var db = NewContext();
        var svc = new LeaveService(db);
        await ((Func<Task>)(() => svc.ApproveAsync(req.Id, emp.Id))).Should().ThrowAsync<InvalidStateTransitionException>();
        await ((Func<Task>)(() => svc.ApproveAsync(Guid.NewGuid(), emp.Id))).Should().ThrowAsync<EntityNotFoundException>();
        await ((Func<Task>)(() => svc.CancelAsync(req.Id))).Should().ThrowAsync<InvalidStateTransitionException>();
        (await BalanceAsync(emp.Id, type.Id)).Item1.Balance.Should().Be(10m);
    }

    [Fact]
    public async Task ApproveAndCancelSequences_KeepBalancePlusUsedConstant()
    {
        var emp = await _data.AddEmployeeAsync();
        var type = await _data.AddLeaveTypeAsync();
        const decimal total = 20m;
        await _data.AddBalanceAsync(emp.Id, type.Id, Year, total);
        var r1 = await _data.AddLeaveRequestAsync(emp.Id, type.Id, Year, 3.5m);
        var r2 = await _data.AddLeaveRequestAsync(emp.Id, type.Id, Year, 0.5m);
        var r3 = await _data.AddLeaveRequestAsync(emp.Id, type.Id, Year, 10m);

        await using var db = NewContext();
        var svc = new LeaveService(db);
        async Task Check(decimal expectedBalance)
        {
            var (b, sum) = await BalanceAsync(emp.Id, type.Id);
            sum.Should().Be(total);
            b.Balance.Should().Be(expectedBalance);
            b.Balance.Should().BeGreaterThanOrEqualTo(0);
        }

        await svc.ApproveAsync(r1.Id, emp.Id); await Check(16.5m);
        await svc.ApproveAsync(r2.Id, emp.Id); await Check(16m);
        await svc.ApproveAsync(r3.Id, emp.Id); await Check(6m);
        await svc.CancelAsync(r1.Id); await Check(9.5m);
        await svc.CancelAsync(r3.Id); await Check(19.5m);
        await svc.CancelAsync(r2.Id); await Check(20m);
        // cancelled requests cannot be approved or cancelled again (no double refund)
        await ((Func<Task>)(() => svc.CancelAsync(r1.Id))).Should().ThrowAsync<InvalidStateTransitionException>();
        await ((Func<Task>)(() => svc.ApproveAsync(r1.Id, emp.Id))).Should().ThrowAsync<InvalidStateTransitionException>();
        await Check(20m);
    }

    [Fact]
    public async Task CancelPending_DoesNotTouchBalance()
    {
        var emp = await _data.AddEmployeeAsync();
        var type = await _data.AddLeaveTypeAsync();
        await _data.AddBalanceAsync(emp.Id, type.Id, Year, 5m);
        var r = await _data.AddLeaveRequestAsync(emp.Id, type.Id, Year, 2m);
        await using var db = NewContext();
        (await new LeaveService(db).CancelAsync(r.Id)).Status.Should().Be(LeaveRequestStatus.Cancelled);
        var (b, _) = await BalanceAsync(emp.Id, type.Id);
        b.Balance.Should().Be(5m);
        b.Used.Should().Be(0m);
    }

    [Fact]
    public async Task TwoContextsUpdatingSameBalance_SecondGetsDbUpdateConcurrencyException()
    {
        var emp = await _data.AddEmployeeAsync();
        var type = await _data.AddLeaveTypeAsync();
        var seeded = await _data.AddBalanceAsync(emp.Id, type.Id, Year, 10m);

        await using var a = NewContext();
        await using var b = NewContext();
        var ba = await a.LeaveBalances.SingleAsync(x => x.Id == seeded.Id);
        var bb = await b.LeaveBalances.SingleAsync(x => x.Id == seeded.Id);
        ba.Balance -= 3m; ba.Used += 3m;
        bb.Balance -= 4m; bb.Used += 4m;

        await a.SaveChangesAsync();
        var act = () => b.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();

        var (final, sum) = await BalanceAsync(emp.Id, type.Id);
        final.Balance.Should().Be(7m);
        final.Used.Should().Be(3m);
        sum.Should().Be(10m);
    }

    [Fact]
    public async Task ParallelApprovals_NeverOverdraw()
    {
        var emp = await _data.AddEmployeeAsync();
        var type = await _data.AddLeaveTypeAsync();
        await _data.AddBalanceAsync(emp.Id, type.Id, Year, 6m);
        var requests = new List<LeaveRequest>();
        for (int i = 0; i < 4; i++) requests.Add(await _data.AddLeaveRequestAsync(emp.Id, type.Id, Year, 2m));

        var tasks = requests.Select(async r =>
        {
            await using var db = NewContext();
            try { await new LeaveService(db).ApproveAsync(r.Id, emp.Id); return (Exception?)null; }
            catch (Exception ex) { return ex; }
        }).ToArray();
        var outcomes = await Task.WhenAll(tasks);
        foreach (var o in outcomes.Where(o => o != null)) _out.WriteLine("Outcome: " + o!.GetType().Name);

        // Only domain-level failures are acceptable.
        outcomes.Where(o => o != null).Should().OnlyContain(o =>
            o is InsufficientLeaveBalanceException || o is ConcurrencyRetryExhaustedException || o is InvalidStateTransitionException,
            "raw database exceptions must not leak from ILeaveService");

        await using var verify = NewContext();
        var approved = await verify.LeaveRequests.CountAsync(r => r.Status == LeaveRequestStatus.Approved);
        var (b, sum) = await BalanceAsync(emp.Id, type.Id);
        b.Balance.Should().BeGreaterThanOrEqualTo(0m);
        sum.Should().Be(6m);
        b.Used.Should().Be(approved * 2m, "Used must equal the days of approved requests (no lost updates)");
        approved.Should().BeLessThanOrEqualTo(3);
        approved.Should().BeGreaterThan(0);
        outcomes.Count(o => o == null).Should().Be(approved);
    }

    [Fact]
    public async Task ParallelApprovals_SameRequest_DeductsOnlyOnce()
    {
        var emp = await _data.AddEmployeeAsync();
        var type = await _data.AddLeaveTypeAsync();
        await _data.AddBalanceAsync(emp.Id, type.Id, Year, 10m);
        var req = await _data.AddLeaveRequestAsync(emp.Id, type.Id, Year, 4m);

        var outcomes = await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            await using var db = NewContext();
            try { await new LeaveService(db).ApproveAsync(req.Id, emp.Id); return (Exception?)null; }
            catch (Exception ex) { return ex; }
        }));

        var (b, sum) = await BalanceAsync(emp.Id, type.Id);
        b.Balance.Should().Be(6m, "a request must be deducted exactly once");
        b.Used.Should().Be(4m);
        sum.Should().Be(10m);
        outcomes.Count(o => o == null).Should().Be(1);
    }
}

public sealed class PayrollAndAssetTests : DatabaseTestBase
{
    private readonly TestData _data;
    private readonly ITestOutputHelper _out;

    public PayrollAndAssetTests(DatabaseFixture fixture, ITestOutputHelper output) : base(fixture)
    {
        _data = new TestData(fixture);
        _out = output;
    }

    // ---- Calculator (pure, but asserts the exact decimal contract) ----

    [Theory]
    [InlineData("0.1", "0.2", "0", "0.5")]
    [InlineData("100.005", "0", "0", "0.5")]
    [InlineData("1000.00", "0.1", "0.2", "0.15")]
    [InlineData("0.01", "0", "0", "0.5")]
    [InlineData("1234.565", "10.005", "3.335", "0.0725")]
    [InlineData("0", "0", "50", "0.3")]
    [InlineData("5000", "0", "0", "1")]
    [InlineData("5000", "0", "0", "0")]
    public void Calculator_NetEqualsGrossMinusDeductionsMinusTax_AndTwoDecimals(string b, string a, string d, string t)
    {
        var r = PayrollCalculator.Calculate(decimal.Parse(b), decimal.Parse(a), decimal.Parse(d), decimal.Parse(t));
        (r.Gross - r.Deductions - r.Tax).Should().Be(r.Net);
        foreach (var v in new[] { r.Gross, r.Deductions, r.Tax, r.Net })
            decimal.Round(v, 2).Should().Be(v);
    }

    [Fact]
    public void Calculator_PointOnePlusPointTwo_IsExactlyPointThree()
    {
        var r = PayrollCalculator.Calculate(0.1m, 0.2m, 0m, 0m);
        r.Gross.Should().Be(0.3m);
        r.Net.Should().Be(0.3m);
    }

    [Fact]
    public void Calculator_MidpointRoundsAwayFromZero()
    {
        // 100.005 -> 100.01 (banker's rounding would give 100.00)
        PayrollCalculator.Calculate(100.005m, 0m, 0m, 0m).Gross.Should().Be(100.01m);
        // tax: 10.05 * 0.5 = 5.025 -> 5.03
        var r = PayrollCalculator.Calculate(10.05m, 0m, 0m, 0.5m);
        r.Tax.Should().Be(5.03m);
        r.Net.Should().Be(5.02m);
    }

    [Fact]
    public void Calculator_DeductionsAboveGross_NoNegativeTax()
    {
        var r = PayrollCalculator.Calculate(100m, 0m, 150m, 0.2m);
        r.Tax.Should().Be(0m);
        r.Net.Should().Be(-50m); // documented: Net = Gross - Deductions - Tax
    }

    [Theory]
    [InlineData(-1, 0, 0, 0.1)]
    [InlineData(1, -1, 0, 0.1)]
    [InlineData(1, 0, -1, 0.1)]
    [InlineData(1, 0, 0, -0.01)]
    [InlineData(1, 0, 0, 1.01)]
    public void Calculator_InvalidInputs_Throw(double b, double a, double d, double t)
    {
        var act = () => PayrollCalculator.Calculate((decimal)b, (decimal)a, (decimal)d, (decimal)t);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task Decimal_RoundTripsThroughNumeric18_2()
    {
        var emp = await _data.AddEmployeeAsync();
        var run = await _data.AddSalaryAsync(emp.Id, 1m); // ensure employee exists; payslip needs a run below
        decimal big = 9999999999999999.99m;
        Guid runId;
        await using (var db = NewContext())
        {
            var pr = new PayrollRun
            {
                PeriodStart = new DateOnly(2030, 1, 1), PeriodEnd = new DateOnly(2030, 1, 31),
                Status = PayrollRunStatus.Completed, TotalGross = big, TotalNet = 0.07m,
            };
            db.PayrollRuns.Add(pr);
            db.Payslips.Add(new Payslip { PayrollRunId = pr.Id, EmployeeId = emp.Id, Gross = big, Deductions = 0.01m, Tax = 0.1m + 0.2m, Net = 0.07m, Status = PayslipStatus.Issued });
            await db.SaveChangesAsync();
            runId = pr.Id;
        }

        await using var verify = NewContext();
        var slip = await verify.Payslips.AsNoTracking().SingleAsync(p => p.PayrollRunId == runId);
        slip.Gross.Should().Be(big);
        slip.Deductions.Should().Be(0.01m);
        slip.Tax.Should().Be(0.3m);
        slip.Net.Should().Be(0.07m);
        (await verify.PayrollRuns.AsNoTracking().SingleAsync(r => r.Id == runId)).TotalGross.Should().Be(big);
    }

    // ---- Payroll service ----

    [Fact]
    public async Task RunPayroll_CreatesRunAndPayslipsForActiveEmployeesOnly_TotalsMatch()
    {
        var e1 = await _data.AddEmployeeAsync();
        var e2 = await _data.AddEmployeeAsync();
        var gone = await _data.AddEmployeeAsync(status: EmployeeStatus.Terminated);
        await _data.AddSalaryAsync(e1.Id, 1000.005m, 0.1m, 100m, 0.2m);
        await _data.AddSalaryAsync(e2.Id, 0.1m, 0.2m, 0m, 0.5m);
        await _data.AddSalaryAsync(gone.Id, 999m);

        await using var db = NewContext();
        var run = await new PayrollService(db).RunPayrollAsync(2025, 2);
        run.Status.Should().Be(PayrollRunStatus.Completed);
        run.PeriodStart.Should().Be(new DateOnly(2025, 2, 1));
        run.PeriodEnd.Should().Be(new DateOnly(2025, 2, 28));

        await using var verify = NewContext();
        var slips = await verify.Payslips.AsNoTracking().Where(p => p.PayrollRunId == run.Id).ToListAsync();
        slips.Should().HaveCount(2);
        slips.Select(s => s.EmployeeId).Should().NotContain(gone.Id);
        slips.ForEach(s => (s.Gross - s.Deductions - s.Tax).Should().Be(s.Net));
        var stored = await verify.PayrollRuns.AsNoTracking().SingleAsync(r => r.Id == run.Id);
        stored.TotalGross.Should().Be(slips.Sum(s => s.Gross));
        stored.TotalNet.Should().Be(slips.Sum(s => s.Net));
    }

    [Fact]
    public async Task RunPayroll_DuplicatePeriod_Rejected_AndNoExtraRowsCreated()
    {
        var e = await _data.AddEmployeeAsync();
        await _data.AddSalaryAsync(e.Id, 1000m);
        await using (var db = NewContext()) await new PayrollService(db).RunPayrollAsync(2025, 3);

        await using (var db = NewContext())
        {
            var act = () => new PayrollService(db).RunPayrollAsync(2025, 3);
            await act.Should().ThrowAsync<DuplicatePayrollRunException>();
        }

        await using var verify = NewContext();
        (await verify.PayrollRuns.CountAsync()).Should().Be(1);
        (await verify.Payslips.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task RunPayroll_ParallelSamePeriod_ExactlyOneRunPersisted()
    {
        var e = await _data.AddEmployeeAsync();
        await _data.AddSalaryAsync(e.Id, 1000m);

        var outcomes = await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            await using var db = NewContext();
            try { await new PayrollService(db).RunPayrollAsync(2025, 4); return (Exception?)null; }
            catch (Exception ex) { return ex; }
        }));
        foreach (var o in outcomes.Where(o => o != null)) _out.WriteLine("Outcome: " + o!.GetType().Name + " / " + o.InnerException?.GetType().Name);

        await using var verify = NewContext();
        (await verify.PayrollRuns.CountAsync()).Should().Be(1);
        (await verify.Payslips.CountAsync()).Should().Be(1);
        outcomes.Count(o => o == null).Should().Be(1);
        outcomes.Where(o => o != null).Should().OnlyContain(o => o is PeopleHubDomainException,
            "losers of the race should get a domain exception, not a raw database error");
    }

    [Fact]
    public async Task RunPayroll_FailureMidWay_RollsBackLeavingNoPartialRun()
    {
        var good = await _data.AddEmployeeAsync();
        var bad = await _data.AddEmployeeAsync();
        await _data.AddSalaryAsync(good.Id, 1000m);
        // base+allowances (1.8e16) overflows numeric(18,2) on Payslip/PayrollRun insert -> database error during SaveChanges.
        await _data.AddSalaryAsync(bad.Id, 9_000_000_000_000_000m, 9_000_000_000_000_000m, 0m, 0m);

        await using (var db = NewContext())
        {
            var act = () => new PayrollService(db).RunPayrollAsync(2025, 5);
            var ex = await act.Should().ThrowAsync<Exception>();
            _out.WriteLine("Failure type: " + ex.Which.GetType().Name);
        }

        await using var verify = NewContext();
        (await verify.PayrollRuns.CountAsync()).Should().Be(0);
        (await verify.Payslips.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task RunPayroll_InvalidPeriod_Throws()
    {
        await using var db = NewContext();
        var svc = new PayrollService(db);
        await ((Func<Task>)(() => svc.RunPayrollAsync(2025, 13))).Should().ThrowAsync<ArgumentOutOfRangeException>();
        await ((Func<Task>)(() => svc.RunPayrollAsync(0, 1))).Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    // ---- Assets ----

    [Fact]
    public async Task Asset_AssignThenReturn_UpdatesStatusAndAssignment()
    {
        var emp = await _data.AddEmployeeAsync();
        var asset = await _data.AddAssetAsync();
        await using var db = NewContext();
        var svc = new AssetService(db);

        var a = await svc.AssignAsync(asset.Id, emp.Id, "laptop");
        a.ReturnedAt.Should().BeNull();
        await using (var v = NewContext())
            (await v.Assets.AsNoTracking().SingleAsync(x => x.Id == asset.Id)).Status.Should().Be(AssetStatus.Assigned);

        await ((Func<Task>)(() => svc.AssignAsync(asset.Id, emp.Id))).Should().ThrowAsync<AssetAlreadyAssignedException>();
        var returned = await svc.ReturnAsync(asset.Id);
        returned.ReturnedAt.Should().NotBeNull();
        await ((Func<Task>)(() => svc.ReturnAsync(asset.Id))).Should().ThrowAsync<InvalidStateTransitionException>();
        await svc.AssignAsync(asset.Id, emp.Id); // re-assignable after return
    }

    [Fact]
    public async Task Asset_ParallelAssign_ExactlyOneActiveAssignment()
    {
        var asset = await _data.AddAssetAsync();
        var employees = new List<Employee>();
        for (int i = 0; i < 6; i++) employees.Add(await _data.AddEmployeeAsync());

        var outcomes = await Task.WhenAll(employees.Select(async e =>
        {
            await using var db = NewContext();
            try { await new AssetService(db).AssignAsync(asset.Id, e.Id); return (Exception?)null; }
            catch (Exception ex) { return ex; }
        }));
        foreach (var o in outcomes.Where(o => o != null)) _out.WriteLine("Outcome: " + o!.GetType().Name + " / " + o.InnerException?.GetType().Name);

        await using var verify = NewContext();
        (await verify.AssetAssignments.CountAsync(a => a.AssetId == asset.Id && a.ReturnedAt == null)).Should().Be(1);
        (await verify.AssetAssignments.CountAsync(a => a.AssetId == asset.Id)).Should().Be(1);
        (await verify.Assets.AsNoTracking().SingleAsync(a => a.Id == asset.Id)).Status.Should().Be(AssetStatus.Assigned);
        outcomes.Count(o => o == null).Should().Be(1);
        outcomes.Where(o => o != null).Should().OnlyContain(o => o is PeopleHubDomainException,
            "losers of the race should get a domain exception (e.g. AssetAlreadyAssigned), not a raw 40001/23505");
    }

    [Fact]
    public async Task Asset_DatabaseRejectsSecondOpenAssignment()
    {
        var emp = await _data.AddEmployeeAsync();
        var asset = await _data.AddAssetAsync();
        await using (var db = NewContext())
        {
            db.AssetAssignments.Add(new AssetAssignment { AssetId = asset.Id, EmployeeId = emp.Id, AssignedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }

        await using var db2 = NewContext();
        db2.AssetAssignments.Add(new AssetAssignment { AssetId = asset.Id, EmployeeId = emp.Id, AssignedAt = DateTimeOffset.UtcNow });
        var act = () => db2.SaveChangesAsync();
        var ex = await act.Should().ThrowAsync<DbUpdateException>();
        AssertDbError(ex.Which, DbErrorKind.UniqueViolation);
    }

    [Fact]
    public void DependencyInjection_ResolvesServices()
    {
        var sp = new ServiceCollection().AddPeopleHubData(Fixture.Provider, Fixture.ConnectionString).BuildServiceProvider();
        using var scope = sp.CreateScope();
        scope.ServiceProvider.GetRequiredService<ILeaveService>().Should().NotBeNull();
        scope.ServiceProvider.GetRequiredService<IPayrollService>().Should().NotBeNull();
        scope.ServiceProvider.GetRequiredService<IAssetService>().Should().NotBeNull();
    }
}
