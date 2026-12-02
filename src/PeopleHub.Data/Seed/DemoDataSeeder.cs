using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Seed;

/// <summary>
/// Idempotent demo dataset. Every row is looked up by its natural key (name, code, email, tag, period, ...) and
/// only inserted when missing, so running it repeatedly never duplicates or overwrites data.
/// Values are already normalized (lower-case emails, upper-case codes) and use example.com addresses only.
/// </summary>
public static class DemoDataSeeder
{
    private sealed record EmployeeSeed(
        string Code, string First, string Last, string Dept, string Title, string? ManagerCode,
        DateOnly Hired, EmployeeStatus Status, DateOnly? Terminated, decimal Base);

    public static async Task SeedAsync(PeopleHubDbContext db, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(db);

        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        int year = today.Year;

        Dictionary<string, Department> departments = await SeedDepartmentsAsync(db, ct);
        Dictionary<string, Designation> designations = await SeedDesignationsAsync(db, ct);
        Dictionary<string, Employee> employees = await SeedEmployeesAsync(db, departments, designations, ct);
        await SeedSalaryStructuresAsync(db, employees, ct);
        await SeedLeaveAsync(db, employees, year, today, ct);
        Dictionary<string, Project> projects = await SeedProjectsAsync(db, employees, today, ct);
        await SeedTimesheetsAsync(db, employees, projects, today, ct);
        await SeedAssetsAsync(db, employees, today, ct);
        await SeedPayrollAsync(db, employees, today, ct);
    }

    private static async Task<Dictionary<string, Department>> SeedDepartmentsAsync(PeopleHubDbContext db, CancellationToken ct)
    {
        string[] names = { "Engineering", "Human Resources", "Finance", "Sales", "Operations" };
        Dictionary<string, Department> existing = await db.Departments.ToDictionaryAsync(d => d.Name, ct);
        foreach (string name in names.Where(n => !existing.ContainsKey(n)))
        {
            var department = new Department { Name = name, Description = $"{name} department" };
            db.Departments.Add(department);
            existing[name] = department;
        }
        await db.SaveChangesAsync(ct);
        return existing;
    }

    private static async Task<Dictionary<string, Designation>> SeedDesignationsAsync(PeopleHubDbContext db, CancellationToken ct)
    {
        (string Title, int Level)[] titles =
        {
            ("Chief Executive", 6), ("Director", 5), ("Engineering Manager", 4), ("Senior Engineer", 3),
            ("Engineer", 2), ("Analyst", 2), ("Associate", 1),
        };
        Dictionary<string, Designation> existing = await db.Designations.ToDictionaryAsync(d => d.Title, ct);
        foreach ((string title, int level) in titles.Where(t => !existing.ContainsKey(t.Title)))
        {
            var designation = new Designation { Title = title, Level = level };
            db.Designations.Add(designation);
            existing[title] = designation;
        }
        await db.SaveChangesAsync(ct);
        return existing;
    }

    private static readonly EmployeeSeed[] EmployeeSeeds =
    {
        new("EMP001", "Alice", "Morgan", "Operations", "Chief Executive", null, new(2019, 1, 7), EmployeeStatus.Active, null, 15000m),
        new("EMP002", "Brian", "Clarke", "Engineering", "Director", "EMP001", new(2019, 3, 4), EmployeeStatus.Active, null, 12000m),
        new("EMP003", "Chloe", "Patel", "Engineering", "Engineering Manager", "EMP002", new(2020, 2, 3), EmployeeStatus.Active, null, 9500m),
        new("EMP004", "Daniel", "Wong", "Engineering", "Senior Engineer", "EMP003", new(2020, 9, 14), EmployeeStatus.Active, null, 8200m),
        new("EMP005", "Elena", "Rossi", "Engineering", "Engineer", "EMP003", new(2021, 6, 1), EmployeeStatus.Active, null, 6800m),
        new("EMP006", "Farid", "Haddad", "Engineering", "Engineer", "EMP003", new(2022, 1, 17), EmployeeStatus.OnLeave, null, 6500m),
        new("EMP007", "Grace", "Nolan", "Human Resources", "Director", "EMP001", new(2019, 8, 12), EmployeeStatus.Active, null, 9000m),
        new("EMP008", "Hiro", "Tanaka", "Human Resources", "Associate", "EMP007", new(2023, 4, 3), EmployeeStatus.Active, null, 4200m),
        new("EMP009", "Isabel", "Duarte", "Finance", "Director", "EMP001", new(2020, 5, 18), EmployeeStatus.Active, null, 9200m),
        new("EMP010", "Jonas", "Berg", "Finance", "Analyst", "EMP009", new(2022, 10, 10), EmployeeStatus.Active, null, 5400m),
        new("EMP011", "Kavya", "Iyer", "Sales", "Analyst", "EMP001", new(2021, 11, 8), EmployeeStatus.Active, null, 5600m),
        new("EMP012", "Liam", "Okafor", "Sales", "Associate", "EMP011", new(2021, 2, 1), EmployeeStatus.Terminated, new(2024, 3, 29), 4000m),
    };

    private static async Task<Dictionary<string, Employee>> SeedEmployeesAsync(
        PeopleHubDbContext db,
        Dictionary<string, Department> departments,
        Dictionary<string, Designation> designations,
        CancellationToken ct)
    {

        EmployeeSeed[] seeds = EmployeeSeeds;
        Dictionary<string, Employee> byCode = await db.Employees.ToDictionaryAsync(e => e.Code, ct);

        // Parents are always listed before their reports, so each pass can resolve ManagerId from byCode.
        foreach (EmployeeSeed seed in seeds.Where(s => !byCode.ContainsKey(s.Code)))
        {
            var employee = new Employee
            {
                Code = seed.Code,
                FirstName = seed.First,
                LastName = seed.Last,
                Email = $"{seed.First}.{seed.Last}@example.com".ToLowerInvariant(),
                Phone = $"+1-555-01{seed.Code[^2..]}",
                HireDate = seed.Hired,
                TerminationDate = seed.Terminated,
                Status = seed.Status,
                DepartmentId = departments[seed.Dept].Id,
                DesignationId = designations[seed.Title].Id,
                ManagerId = seed.ManagerCode is null ? null : byCode[seed.ManagerCode].Id,
            };
            db.Employees.Add(employee);
            byCode[seed.Code] = employee;
        }
        await db.SaveChangesAsync(ct);

        return byCode;
    }

    private static async Task SeedSalaryStructuresAsync(
        PeopleHubDbContext db, Dictionary<string, Employee> employees, CancellationToken ct)
    {
        var existing = (await db.SalaryStructures.Select(s => new { s.EmployeeId, s.EffectiveFrom }).ToListAsync(ct))
            .Select(s => (s.EmployeeId, s.EffectiveFrom))
            .ToHashSet();

        foreach ((string code, Employee employee) in employees)
        {
            EmployeeSeed salary = EmployeeSeeds.Single(x => x.Code == code);
            DateOnly from = employee.HireDate;
            if (existing.Contains((employee.Id, from)))
            {
                continue;
            }
            db.SalaryStructures.Add(new SalaryStructure
            {
                EmployeeId = employee.Id,
                EffectiveFrom = from,
                EffectiveTo = salary.Terminated,
                Currency = "USD",
                BaseSalary = salary.Base,
                Allowances = Math.Round(salary.Base * 0.10m, 2),
                Deductions = Math.Round(salary.Base * 0.05m, 2),
                TaxRate = salary.Base >= 9000m ? 0.2500m : 0.1800m,
            });
        }
        await db.SaveChangesAsync(ct);
    }

    private static async Task SeedLeaveAsync(
        PeopleHubDbContext db, Dictionary<string, Employee> employees, int year, DateOnly today, CancellationToken ct)
    {
        (string Name, decimal Days, bool Paid)[] types =
        {
            ("Annual Leave", 20m, true), ("Sick Leave", 10m, true), ("Unpaid Leave", 0m, false),
        };
        Dictionary<string, LeaveType> leaveTypes = await db.LeaveTypes.ToDictionaryAsync(t => t.Name, ct);
        foreach ((string name, decimal days, bool paid) in types.Where(t => !leaveTypes.ContainsKey(t.Name)))
        {
            var leaveType = new LeaveType { Name = name, DefaultDaysPerYear = days, IsPaid = paid };
            db.LeaveTypes.Add(leaveType);
            leaveTypes[name] = leaveType;
        }
        await db.SaveChangesAsync(ct);

        var existingBalances = (await db.LeaveBalances.Where(b => b.Year == year)
                .Select(b => new { b.EmployeeId, b.LeaveTypeId }).ToListAsync(ct))
            .Select(b => (b.EmployeeId, b.LeaveTypeId))
            .ToHashSet();

        foreach (Employee employee in employees.Values.Where(e => e.Status != EmployeeStatus.Terminated))
        {
            foreach (LeaveType type in leaveTypes.Values.Where(t => t.DefaultDaysPerYear > 0))
            {
                if (existingBalances.Contains((employee.Id, type.Id)))
                {
                    continue;
                }
                bool usedSome = type.Name == "Annual Leave" && employee.Code is "EMP004" or "EMP006";
                decimal used = usedSome ? 3m : 0m;
                db.LeaveBalances.Add(new LeaveBalance
                {
                    EmployeeId = employee.Id,
                    LeaveTypeId = type.Id,
                    Year = year,
                    Balance = type.DefaultDaysPerYear - used,
                    Used = used,
                });
            }
        }

        // One approved and one pending request (reason acts as the natural key).
        await AddLeaveRequestAsync(db, employees["EMP006"], leaveTypes["Annual Leave"], today.AddDays(-2), today.AddDays(0),
            3m, "Seed: approved family trip", LeaveRequestStatus.Approved, employees["EMP003"], ct);
        await AddLeaveRequestAsync(db, employees["EMP005"], leaveTypes["Annual Leave"], today.AddDays(14), today.AddDays(15),
            2m, "Seed: pending long weekend", LeaveRequestStatus.Pending, null, ct);
        await db.SaveChangesAsync(ct);
    }

    private static async Task AddLeaveRequestAsync(
        PeopleHubDbContext db, Employee employee, LeaveType type, DateOnly start, DateOnly end, decimal days,
        string reason, LeaveRequestStatus status, Employee? reviewer, CancellationToken ct)
    {
        if (await db.LeaveRequests.AnyAsync(r => r.EmployeeId == employee.Id && r.Reason == reason, ct))
        {
            return;
        }
        db.LeaveRequests.Add(new LeaveRequest
        {
            EmployeeId = employee.Id,
            LeaveTypeId = type.Id,
            StartDate = start,
            EndDate = end,
            Days = days,
            Reason = reason,
            Status = status,
            ReviewedById = reviewer?.Id,
            ReviewedAt = reviewer is null ? null : DateTimeOffset.UtcNow,
        });
    }

    private static async Task<Dictionary<string, Project>> SeedProjectsAsync(
        PeopleHubDbContext db, Dictionary<string, Employee> employees, DateOnly today, CancellationToken ct)
    {
        (string Code, string Name, string Manager, decimal Budget, ProjectStatus Status, string[] Team)[] seeds =
        {
            ("PRJ-ATLAS", "Atlas Platform Rebuild", "EMP003", 250000m, ProjectStatus.Active, new[] { "EMP004", "EMP005", "EMP006" }),
            ("PRJ-ORION", "Orion Payroll Integration", "EMP009", 90000m, ProjectStatus.Active, new[] { "EMP010", "EMP004" }),
            ("PRJ-NOVA", "Nova Hiring Portal", "EMP007", 40000m, ProjectStatus.Planned, new[] { "EMP008" }),
        };

        Dictionary<string, Project> projects = await db.Projects.ToDictionaryAsync(p => p.Code, ct);
        foreach (var seed in seeds.Where(s => !projects.ContainsKey(s.Code)))
        {
            var project = new Project
            {
                Code = seed.Code,
                Name = seed.Name,
                Description = $"{seed.Name} (demo)",
                StartDate = today.AddMonths(-6),
                Budget = seed.Budget,
                Status = seed.Status,
                ManagerId = employees[seed.Manager].Id,
            };
            db.Projects.Add(project);
            projects[seed.Code] = project;
        }
        await db.SaveChangesAsync(ct);

        var assigned = (await db.ProjectAssignments.Select(a => new { a.ProjectId, a.EmployeeId }).ToListAsync(ct))
            .Select(a => (a.ProjectId, a.EmployeeId))
            .ToHashSet();
        foreach (var seed in seeds)
        {
            Project project = projects[seed.Code];
            foreach (string code in seed.Team.Prepend(seed.Manager))
            {
                Employee member = employees[code];
                if (!assigned.Add((project.Id, member.Id)))
                {
                    continue;
                }
                db.ProjectAssignments.Add(new ProjectAssignment
                {
                    ProjectId = project.Id,
                    EmployeeId = member.Id,
                    Role = code == seed.Manager ? "Project Manager" : "Contributor",
                    AllocationPercent = code == seed.Manager ? 30m : 50m,
                    StartDate = project.StartDate,
                });
            }
        }

        Project atlas = projects["PRJ-ATLAS"];
        string[] taskTitles = { "Design data model", "Implement API endpoints", "Write integration tests" };
        for (int i = 0; i < taskTitles.Length; i++)
        {
            string title = taskTitles[i];
            if (await db.Tasks.AnyAsync(t => t.ProjectId == atlas.Id && t.Title == title, ct))
            {
                continue;
            }
            db.Tasks.Add(new ProjectTask
            {
                ProjectId = atlas.Id,
                Title = title,
                AssigneeId = employees[i == 0 ? "EMP004" : "EMP005"].Id,
                Status = (WorkItemStatus)i,
                DueDate = today.AddDays(7 * (i + 1)),
                EstimatedHours = 16m * (i + 1),
            });
        }
        await db.SaveChangesAsync(ct);
        return projects;
    }

    private static async Task SeedTimesheetsAsync(
        PeopleHubDbContext db, Dictionary<string, Employee> employees, Dictionary<string, Project> projects,
        DateOnly today, CancellationToken ct)
    {
        DateOnly thisMonday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        Employee manager = employees["EMP003"];
        Project atlas = projects["PRJ-ATLAS"];

        (string Code, int WeeksAgo, TimesheetStatus Status)[] seeds =
        {
            ("EMP004", 0, TimesheetStatus.Draft),
            ("EMP005", 1, TimesheetStatus.Submitted),
            ("EMP004", 2, TimesheetStatus.Approved),
            ("EMP006", 2, TimesheetStatus.Rejected),
        };

        foreach ((string code, int weeksAgo, TimesheetStatus status) in seeds)
        {
            Employee employee = employees[code];
            DateOnly weekStart = thisMonday.AddDays(-7 * weeksAgo);
            if (await db.Timesheets.AnyAsync(t => t.EmployeeId == employee.Id && t.WeekStartDate == weekStart, ct))
            {
                continue;
            }

            var sheet = new Timesheet { EmployeeId = employee.Id, WeekStartDate = weekStart, Status = status };
            if (status != TimesheetStatus.Draft)
            {
                sheet.SubmittedAt = DateTimeOffset.UtcNow.AddDays(-7 * weeksAgo);
            }
            if (status == TimesheetStatus.Approved)
            {
                sheet.ApprovedById = manager.Id;
            }
            if (status == TimesheetStatus.Rejected)
            {
                sheet.RejectedById = manager.Id;
                sheet.RejectionReason = "Seed: hours missing for Friday";
            }
            db.Timesheets.Add(sheet);

            for (int day = 0; day < 5; day++)
            {
                db.TimesheetEntries.Add(new TimesheetEntry
                {
                    TimesheetId = sheet.Id,
                    ProjectId = atlas.Id,
                    WorkDate = weekStart.AddDays(day),
                    Hours = 8m,
                    Notes = "Demo work",
                });
            }
        }
        await db.SaveChangesAsync(ct);
    }

    private static async Task SeedAssetsAsync(
        PeopleHubDbContext db, Dictionary<string, Employee> employees, DateOnly today, CancellationToken ct)
    {
        (string Tag, string Name, string Category, decimal Cost)[] seeds =
        {
            ("LAP-001", "Laptop 14 inch", "Laptop", 1800m),
            ("LAP-002", "Laptop 16 inch", "Laptop", 2400m),
            ("MON-001", "27 inch Monitor", "Monitor", 450m),
        };
        Dictionary<string, Asset> assets = await db.Assets.ToDictionaryAsync(a => a.Tag, ct);
        foreach (var seed in seeds.Where(s => !assets.ContainsKey(s.Tag)))
        {
            var asset = new Asset
            {
                Tag = seed.Tag,
                Name = seed.Name,
                Category = seed.Category,
                SerialNumber = $"SN-{seed.Tag}",
                PurchaseDate = today.AddMonths(-10),
                PurchaseCost = seed.Cost,
                Status = seed.Tag == "LAP-001" ? AssetStatus.Assigned : AssetStatus.Available,
            };
            db.Assets.Add(asset);
            assets[seed.Tag] = asset;
        }
        await db.SaveChangesAsync(ct);

        Asset laptop = assets["LAP-001"];
        if (!await db.AssetAssignments.AnyAsync(a => a.AssetId == laptop.Id, ct))
        {
            db.AssetAssignments.Add(new AssetAssignment
            {
                AssetId = laptop.Id,
                EmployeeId = employees["EMP004"].Id,
                AssignedAt = DateTimeOffset.UtcNow.AddMonths(-9),
                Notes = "Primary work laptop",
            });
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task SeedPayrollAsync(
        PeopleHubDbContext db, Dictionary<string, Employee> employees, DateOnly today, CancellationToken ct)
    {
        DateOnly periodStart = new DateOnly(today.Year, today.Month, 1).AddMonths(-1);
        DateOnly periodEnd = periodStart.AddMonths(1).AddDays(-1);
        if (await db.PayrollRuns.AnyAsync(r => r.PeriodStart == periodStart && r.PeriodEnd == periodEnd
                                              && r.Status != PayrollRunStatus.Cancelled, ct))
        {
            return;
        }

        List<Guid> employeeIds = employees.Values.Where(e => e.Status == EmployeeStatus.Active).Select(e => e.Id).ToList();
        List<SalaryStructure> structures = await db.SalaryStructures
            .Where(s => employeeIds.Contains(s.EmployeeId) && s.EffectiveFrom <= periodEnd
                        && (s.EffectiveTo == null || s.EffectiveTo >= periodStart))
            .ToListAsync(ct);

        var run = new PayrollRun
        {
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            Status = PayrollRunStatus.Completed,
            ProcessedAt = DateTimeOffset.UtcNow,
        };
        foreach (SalaryStructure s in structures.OrderBy(s => s.EmployeeId))
        {
            PayslipAmounts amounts = PayrollCalculator.Calculate(s.BaseSalary, s.Allowances, s.Deductions, s.TaxRate);
            db.Payslips.Add(new Payslip
            {
                PayrollRunId = run.Id,
                EmployeeId = s.EmployeeId,
                Gross = amounts.Gross,
                Deductions = amounts.Deductions,
                Tax = amounts.Tax,
                Net = amounts.Net,
                Status = PayslipStatus.Paid,
            });
            run.TotalGross += amounts.Gross;
            run.TotalNet += amounts.Net;
        }
        db.PayrollRuns.Add(run);
        await db.SaveChangesAsync(ct);
    }
}
