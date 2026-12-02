using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Interceptors;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Seed;
using Xunit;

namespace PeopleHub.IntegrationTests;

public sealed class StreamDAuditAndSeedTests : DatabaseTestBase
{
    private static readonly Guid ActorGuid = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private sealed class FixedActor : ICurrentActor
    {
        public Guid? ActorId => ActorGuid;
    }

    public StreamDAuditAndSeedTests(DatabaseFixture fixture) : base(fixture)
    {
    }

    private PeopleHubDbContext NewAuditedContext()
    {
        var builder = new DbContextOptionsBuilder<PeopleHubDbContext>();
        DependencyInjection.ConfigurePeopleHubOptions(builder, Fixture.Provider, Fixture.ConnectionString);
        builder.AddInterceptors(new AuditSaveChangesInterceptor(new FixedActor()));
        return new PeopleHubDbContext(builder.Options);
    }

    private static JsonElement Json(string? json)
    {
        json.Should().NotBeNull();
        return JsonDocument.Parse(json!).RootElement;
    }

    [Fact]
    public async Task Insert_update_delete_each_write_an_audit_row_with_values()
    {
        var department = new Department { Name = "Audit Dept", Description = "first" };

        await using (var db = NewAuditedContext())
        {
            db.Departments.Add(department);
            await db.SaveChangesAsync();
        }
        await using (var db = NewAuditedContext())
        {
            var loaded = await db.Departments.SingleAsync(d => d.Id == department.Id);
            loaded.Description = "second";
            await db.SaveChangesAsync();
        }
        await using (var db = NewAuditedContext())
        {
            var loaded = await db.Departments.SingleAsync(d => d.Id == department.Id);
            db.Departments.Remove(loaded);
            await db.SaveChangesAsync();
        }

        await using var read = NewContext();
        var logs = await read.AuditLogs.Where(a => a.EntityName == nameof(Department))
            .OrderBy(a => a.CreatedAt).ToListAsync();

        logs.Select(l => l.Action).Should().Equal("Insert", "Update", "Delete");
        logs.Should().OnlyContain(l => l.EntityId == department.Id.ToString() && l.ActorId == ActorGuid);
        logs.Should().OnlyContain(l => l.CreatedAt.Offset == TimeSpan.Zero);

        logs[0].OldValues.Should().BeNull();
        Json(logs[0].NewValues).GetProperty("Name").GetString().Should().Be("Audit Dept");

        Json(logs[1].OldValues).GetProperty("Description").GetString().Should().Be("first");
        Json(logs[1].NewValues).GetProperty("Description").GetString().Should().Be("second");
        Json(logs[1].NewValues).TryGetProperty("Name", out _).Should().BeFalse("only changed columns are logged");

        logs[2].NewValues.Should().BeNull();
        Json(logs[2].OldValues).GetProperty("Description").GetString().Should().Be("second");
    }

    [Fact]
    public async Task Concurrency_tokens_are_not_logged_and_enums_are_strings()
    {
        var data = new TestData(Fixture);
        Employee employee = await data.AddEmployeeAsync();

        await using (var db = NewAuditedContext())
        {
            var loaded = await db.Employees.SingleAsync(e => e.Id == employee.Id);
            loaded.Status = EmployeeStatus.OnLeave;
            await db.SaveChangesAsync();
            loaded.Phone = "+1-555-0100";
            await db.SaveChangesAsync();
        }

        await using var read = NewContext();
        var logs = await read.AuditLogs.Where(a => a.EntityName == nameof(Employee) && a.Action == "Update")
            .OrderBy(a => a.CreatedAt).ToListAsync();
        logs.Should().HaveCount(2);
        Json(logs[0].NewValues).GetProperty("Status").GetString().Should().Be("OnLeave");
        Json(logs[0].OldValues).GetProperty("Status").GetString().Should().Be("Active");
        logs.SelectMany(l => new[] { l.OldValues, l.NewValues })
            .Should().NotContain(v => v != null && (v.Contains("Version") || v.Contains("row_version") || v.Contains("UpdatedAt")));
    }

    [Fact]
    public async Task Rolled_back_transaction_leaves_no_audit_rows()
    {
        await using (var db = NewAuditedContext())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            db.Departments.Add(new Department { Name = "Rolled back" });
            await db.SaveChangesAsync();
            await tx.RollbackAsync();
        }

        await using var read = NewContext();
        (await read.Departments.AnyAsync(d => d.Name == "Rolled back")).Should().BeFalse();
        (await read.AuditLogs.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Failed_save_does_not_leave_audit_rows_and_retry_does_not_duplicate()
    {
        await using (var db = NewAuditedContext())
        {
            db.Departments.Add(new Department { Name = "Dup" });
            await db.SaveChangesAsync();
        }

        await using (var db = NewAuditedContext())
        {
            var clash = new Department { Name = "Dup" };
            db.Departments.Add(clash);
            await FluentActions.Awaiting(() => db.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>();

            clash.Name = "Not Dup";
            await db.SaveChangesAsync();
        }

        await using var read = NewContext();
        (await read.AuditLogs.CountAsync(a => a.Action == "Insert")).Should().Be(2);
    }

    [Fact]
    public async Task Audit_and_notification_rows_are_not_themselves_audited()
    {
        var data = new TestData(Fixture);
        Employee employee = await data.AddEmployeeAsync();

        await using (var db = NewAuditedContext())
        {
            db.Notifications.Add(new Notification { RecipientId = employee.Id, Type = "t", Title = "hello" });
            await db.SaveChangesAsync();
        }

        await using var read = NewContext();
        (await read.AuditLogs.CountAsync()).Should().Be(0);
    }

    [Theory]
    [InlineData("Password", true)]
    [InlineData("ApiSecret", true)]
    [InlineData("RefreshToken", true)]
    [InlineData("BankAccountNumber", true)]
    [InlineData("FirstName", false)]
    [InlineData("Email", false)]
    public void Sensitive_property_names_are_detected(string name, bool expected)
    {
        AuditSaveChangesInterceptor.IsSensitiveProperty(name).Should().Be(expected);
    }

    [Fact]
    public async Task Seeder_is_idempotent_and_satisfies_constraints()
    {
        await using (var db = NewContext())
        {
            await DemoDataSeeder.SeedAsync(db);
        }
        var first = await CountsAsync();

        await using (var db = NewContext())
        {
            await DemoDataSeeder.SeedAsync(db);
        }
        var second = await CountsAsync();

        second.Should().Equal(first);
        first["employees"].Should().BeGreaterOrEqualTo(12);
        first["payroll_runs"].Should().Be(1);
        first["assets"].Should().BeGreaterThan(0);

        await using var read = NewContext();
        (await read.Employees.CountAsync(e => e.Status == EmployeeStatus.Terminated)).Should().Be(1);
        (await read.Employees.AnyAsync(e => e.Email != e.Email.ToLower() || e.Code != e.Code.ToUpper())).Should().BeFalse();
        (await read.Timesheets.Select(t => t.Status).Distinct().CountAsync()).Should().Be(4);
        (await read.Timesheets.Select(t => t.WeekStartDate).ToListAsync())
            .Should().OnlyContain(d => d.DayOfWeek == DayOfWeek.Monday);
    }

    private async Task<Dictionary<string, int>> CountsAsync()
    {
        await using var db = NewContext();
        return new Dictionary<string, int>
        {
            ["departments"] = await db.Departments.CountAsync(),
            ["designations"] = await db.Designations.CountAsync(),
            ["employees"] = await db.Employees.CountAsync(),
            ["salary"] = await db.SalaryStructures.CountAsync(),
            ["leave_types"] = await db.LeaveTypes.CountAsync(),
            ["leave_balances"] = await db.LeaveBalances.CountAsync(),
            ["leave_requests"] = await db.LeaveRequests.CountAsync(),
            ["projects"] = await db.Projects.CountAsync(),
            ["assignments"] = await db.ProjectAssignments.CountAsync(),
            ["tasks"] = await db.Tasks.CountAsync(),
            ["timesheets"] = await db.Timesheets.CountAsync(),
            ["entries"] = await db.TimesheetEntries.CountAsync(),
            ["assets"] = await db.Assets.CountAsync(),
            ["asset_assignments"] = await db.AssetAssignments.CountAsync(),
            ["payroll_runs"] = await db.PayrollRuns.CountAsync(),
            ["payslips"] = await db.Payslips.CountAsync(),
        };
    }
}
