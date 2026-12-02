using PeopleHub.Data.Entities;

namespace PeopleHub.IntegrationTests;

/// <summary>Helpers that persist minimal valid fixtures using their own context.</summary>
public sealed class TestData
{
    private readonly DatabaseFixture _fixture;
    private int _seq;

    public TestData(DatabaseFixture fixture) => _fixture = fixture;

    private string Next() => Interlocked.Increment(ref _seq).ToString();

    public async Task<Department> AddDepartmentAsync(string? name = null)
    {
        await using var db = _fixture.CreateContext();
        var d = new Department { Name = name ?? "Dept " + Guid.NewGuid() };
        db.Departments.Add(d);
        await db.SaveChangesAsync();
        return d;
    }

    public async Task<Designation> AddDesignationAsync()
    {
        await using var db = _fixture.CreateContext();
        var d = new Designation { Title = "Title " + Guid.NewGuid(), Level = 1 };
        db.Designations.Add(d);
        await db.SaveChangesAsync();
        return d;
    }

    public async Task<Employee> AddEmployeeAsync(Guid? departmentId = null, Guid? designationId = null,
        string? email = null, string? code = null, EmployeeStatus status = EmployeeStatus.Active)
    {
        departmentId ??= (await AddDepartmentAsync()).Id;
        designationId ??= (await AddDesignationAsync()).Id;
        string n = Next();
        await using var db = _fixture.CreateContext();
        var e = new Employee
        {
            Code = code ?? "E" + n + Guid.NewGuid().ToString("N")[..6],
            FirstName = "First" + n,
            LastName = "Last" + n,
            Email = email ?? $"e{n}-{Guid.NewGuid():N}@example.test",
            HireDate = new DateOnly(2020, 1, 1),
            Status = status,
            DepartmentId = departmentId.Value,
            DesignationId = designationId.Value,
        };
        db.Employees.Add(e);
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<LeaveType> AddLeaveTypeAsync()
    {
        await using var db = _fixture.CreateContext();
        var t = new LeaveType { Name = "Leave " + Guid.NewGuid(), DefaultDaysPerYear = 20 };
        db.LeaveTypes.Add(t);
        await db.SaveChangesAsync();
        return t;
    }

    public async Task<LeaveBalance> AddBalanceAsync(Guid employeeId, Guid leaveTypeId, int year, decimal balance, decimal used = 0)
    {
        await using var db = _fixture.CreateContext();
        var b = new LeaveBalance { EmployeeId = employeeId, LeaveTypeId = leaveTypeId, Year = year, Balance = balance, Used = used };
        db.LeaveBalances.Add(b);
        await db.SaveChangesAsync();
        return b;
    }

    public async Task<LeaveRequest> AddLeaveRequestAsync(Guid employeeId, Guid leaveTypeId, int year, decimal days,
        LeaveRequestStatus status = LeaveRequestStatus.Pending)
    {
        await using var db = _fixture.CreateContext();
        var r = new LeaveRequest
        {
            EmployeeId = employeeId,
            LeaveTypeId = leaveTypeId,
            StartDate = new DateOnly(year, 3, 1),
            EndDate = new DateOnly(year, 3, 1).AddDays((int)Math.Max(0, Math.Ceiling(days) - 1)),
            Days = days,
            Status = status,
        };
        db.LeaveRequests.Add(r);
        await db.SaveChangesAsync();
        return r;
    }

    public async Task<SalaryStructure> AddSalaryAsync(Guid employeeId, decimal baseSalary, decimal allowances = 0,
        decimal deductions = 0, decimal taxRate = 0.2m)
    {
        await using var db = _fixture.CreateContext();
        var s = new SalaryStructure
        {
            EmployeeId = employeeId,
            EffectiveFrom = new DateOnly(2020, 1, 1),
            BaseSalary = baseSalary,
            Allowances = allowances,
            Deductions = deductions,
            TaxRate = taxRate,
        };
        db.SalaryStructures.Add(s);
        await db.SaveChangesAsync();
        return s;
    }

    public async Task<Asset> AddAssetAsync()
    {
        await using var db = _fixture.CreateContext();
        var a = new Asset { Tag = "TAG-" + Guid.NewGuid().ToString("N")[..10], Name = "Laptop", PurchaseCost = 1000m };
        db.Assets.Add(a);
        await db.SaveChangesAsync();
        return a;
    }
}
