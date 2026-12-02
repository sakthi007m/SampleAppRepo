using System.Data;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;

namespace PeopleHub.Data.Services;

/// <summary>Monetary result of one payslip calculation; all values are rounded to 2 decimal places.</summary>
public readonly record struct PayslipAmounts(decimal Gross, decimal Deductions, decimal Tax, decimal Net);

public static class PayrollCalculator
{
    /// <summary>
    /// Gross = baseSalary + allowances; Tax = (Gross - Deductions, floored at 0) * taxRate;
    /// Net = Gross - Deductions - Tax. Every component is rounded to 2dp (MidpointRounding.AwayFromZero)
    /// before Net is derived, so Gross - Deductions - Tax == Net exactly.
    /// <paramref name="taxRate"/> is a fraction in [0, 1] (0.2 = 20%).
    /// </summary>
    public static PayslipAmounts Calculate(decimal baseSalary, decimal allowances, decimal deductions, decimal taxRate)
    {
        if (baseSalary < 0) throw new ArgumentOutOfRangeException(nameof(baseSalary), baseSalary, "Base salary cannot be negative.");
        if (allowances < 0) throw new ArgumentOutOfRangeException(nameof(allowances), allowances, "Allowances cannot be negative.");
        if (deductions < 0) throw new ArgumentOutOfRangeException(nameof(deductions), deductions, "Deductions cannot be negative.");
        if (taxRate < 0m || taxRate > 1m) throw new ArgumentOutOfRangeException(nameof(taxRate), taxRate, "Tax rate must be a fraction between 0 and 1.");

        decimal gross = Round(baseSalary + allowances);
        decimal roundedDeductions = Round(deductions);
        decimal taxable = Math.Max(0m, gross - roundedDeductions);
        decimal tax = Round(taxable * taxRate);
        decimal net = gross - roundedDeductions - tax;
        return new PayslipAmounts(gross, roundedDeductions, tax, net);
    }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}

public interface IPayrollService
{
    /// <summary>
    /// Creates a Completed PayrollRun for the calendar month plus one Payslip per Active employee that has an
    /// effective SalaryStructure, all in one transaction. Throws DuplicatePayrollRunException if a non-cancelled
    /// run already exists for the period.
    /// </summary>
    Task<PayrollRun> RunPayrollAsync(int year, int month, CancellationToken cancellationToken = default);

    /// <summary>Runs, most recent period first.</summary>
    Task<PagedResult<PayrollRun>> ListRunsAsync(int page = 1, int pageSize = 50, CancellationToken cancellationToken = default);

    Task<PayrollRun> GetRunAsync(Guid payrollRunId, CancellationToken cancellationToken = default);

    Task<PagedResult<Payslip>> ListPayslipsAsync(Guid? payrollRunId, Guid? employeeId, int page = 1, int pageSize = 50,
        CancellationToken cancellationToken = default);
}

public sealed class PayrollService : IPayrollService
{
    private readonly PeopleHubDbContext _db;

    public PayrollService(PeopleHubDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public const string ActivePeriodIndexName = "ux_payroll_runs_period_active";

    public async Task<PayrollRun> RunPayrollAsync(int year, int month, CancellationToken cancellationToken = default)
    {
        if (year < 1 || year > 9999) throw new ArgumentOutOfRangeException(nameof(year), year, "Year must be between 1 and 9999.");
        if (month < 1 || month > 12) throw new ArgumentOutOfRangeException(nameof(month), month, "Month must be between 1 and 12.");

        var periodStart = new DateOnly(year, month, 1);
        var periodEnd = periodStart.AddMonths(1).AddDays(-1);

        try
        {
            return await RunPayrollCoreAsync(year, month, periodStart, periodEnd, cancellationToken);
        }
        catch (Exception ex) when (DbErrorClassifier.IsUniqueViolationOf(ex, ActivePeriodIndexName))
        {
            throw new DuplicatePayrollRunException(year, month);
        }
    }

    private Task<PayrollRun> RunPayrollCoreAsync(
        int year, int month, DateOnly periodStart, DateOnly periodEnd, CancellationToken cancellationToken)
    {
        return TransactionRunner.ExecuteAsync(_db, nameof(RunPayrollAsync), IsolationLevel.Serializable, async ct =>
        {
            bool exists = await _db.PayrollRuns.AnyAsync(r =>
                r.PeriodStart == periodStart && r.PeriodEnd == periodEnd && r.Status != PayrollRunStatus.Cancelled, ct);
            if (exists)
            {
                throw new DuplicatePayrollRunException(year, month);
            }

            var structures = await (
                from s in _db.SalaryStructures
                join e in _db.Employees on s.EmployeeId equals e.Id
                where e.Status == EmployeeStatus.Active
                      && s.EffectiveFrom <= periodEnd
                      && (s.EffectiveTo == null || s.EffectiveTo >= periodStart)
                select s).AsNoTracking().ToListAsync(ct);

            // One structure per employee: the most recently effective.
            var latestPerEmployee = structures
                .GroupBy(s => s.EmployeeId)
                .Select(g => g.OrderByDescending(s => s.EffectiveFrom).ThenByDescending(s => s.CreatedAt).First())
                .OrderBy(s => s.EmployeeId)
                .ToList();

            var run = new PayrollRun
            {
                PeriodStart = periodStart,
                PeriodEnd = periodEnd,
                Status = PayrollRunStatus.Completed,
                ProcessedAt = DateTimeOffset.UtcNow,
            };

            decimal totalGross = 0m;
            decimal totalNet = 0m;
            foreach (SalaryStructure s in latestPerEmployee)
            {
                PayslipAmounts amounts = PayrollCalculator.Calculate(s.BaseSalary, s.Allowances, s.Deductions, s.TaxRate);
                _db.Payslips.Add(new Payslip
                {
                    PayrollRunId = run.Id,
                    EmployeeId = s.EmployeeId,
                    Gross = amounts.Gross,
                    Deductions = amounts.Deductions,
                    Tax = amounts.Tax,
                    Net = amounts.Net,
                    Status = PayslipStatus.Issued,
                });
                totalGross += amounts.Gross;
                totalNet += amounts.Net;
            }

            run.TotalGross = totalGross;
            run.TotalNet = totalNet;
            _db.PayrollRuns.Add(run);

            await _db.SaveChangesAsync(ct);
            return run;
        }, cancellationToken);
    }

    public async Task<PagedResult<PayrollRun>> ListRunsAsync(int page = 1, int pageSize = 50, CancellationToken cancellationToken = default)
    {
        Paging.Validate(page, pageSize);
        IQueryable<PayrollRun> query = _db.PayrollRuns.AsNoTracking();
        int total = await query.CountAsync(cancellationToken);
        List<PayrollRun> items = await query
            .OrderByDescending(r => r.PeriodStart).ThenBy(r => r.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PagedResult<PayrollRun>(items, page, pageSize, total);
    }

    public async Task<PayrollRun> GetRunAsync(Guid payrollRunId, CancellationToken cancellationToken = default)
    {
        return await _db.PayrollRuns.AsNoTracking().FirstOrDefaultAsync(r => r.Id == payrollRunId, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(PayrollRun), payrollRunId);
    }

    public async Task<PagedResult<Payslip>> ListPayslipsAsync(Guid? payrollRunId, Guid? employeeId, int page = 1, int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        Paging.Validate(page, pageSize);
        IQueryable<Payslip> query = _db.Payslips.AsNoTracking();
        if (payrollRunId.HasValue) query = query.Where(p => p.PayrollRunId == payrollRunId.Value);
        if (employeeId.HasValue) query = query.Where(p => p.EmployeeId == employeeId.Value);

        int total = await query.CountAsync(cancellationToken);
        List<Payslip> items = await query
            .OrderBy(p => p.PayrollRunId).ThenBy(p => p.EmployeeId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PagedResult<Payslip>(items, page, pageSize, total);
    }
}
