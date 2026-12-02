using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using PeopleHub.Data.Entities;
using PeopleHub.Data;
using PeopleHub.Data.Providers;
using Xunit;

namespace PeopleHub.IntegrationTests;

public sealed class SchemaAndConstraintTests : DatabaseTestBase
{
    private readonly TestData _data;

    public SchemaAndConstraintTests(DatabaseFixture fixture) : base(fixture) => _data = new TestData(fixture);

    // ---- Migrations ----

    [Fact]
    public async Task Migrations_ExistAndAreAllApplied()
    {
        await using var db = NewContext();
        db.GetService<IMigrationsAssembly>().Migrations.Should().NotBeEmpty("a migration must exist in PeopleHub.Data");
        (await db.Database.GetPendingMigrationsAsync()).Should().BeEmpty();
        (await db.Database.GetAppliedMigrationsAsync()).Should().NotBeEmpty();
    }

    [Fact]
    public async Task Migrations_HaveNoPendingModelChanges()
    {
        await using var db = NewContext();
        var snapshotModel = db.GetService<IMigrationsAssembly>().ModelSnapshot?.Model;
        snapshotModel.Should().NotBeNull("a model snapshot must exist");
        var differ = db.GetService<IMigrationsModelDiffer>();
        var finalized = db.GetService<IModelRuntimeInitializer>().Initialize(
            (IModel)snapshotModel!, designTime: true, validationLogger: null);
        var current = db.GetService<IDesignTimeModel>().Model;

        IReadOnlyList<MigrationOperation> ops = differ.GetDifferences(
            finalized.GetRelationalModel(), current.GetRelationalModel());
        ops.Should().BeEmpty("the snapshot must match the current model (run dotnet ef migrations add)");
    }

    [Fact]
    public async Task Migrations_ApplyFromScratchOnEmptyDatabase()
    {
        // Needs CREATE DATABASE rights; create a throwaway database next to the shared one.
        var (scratch, scratchConnection) = await Fixture.CreateScratchDatabaseAsync();
        try
        {
            await using var db = Fixture.CreateContext(scratchConnection);
            await db.Database.MigrateAsync();
            (await db.Database.GetPendingMigrationsAsync()).Should().BeEmpty();
            (await db.Employees.CountAsync()).Should().Be(0);
            (await db.Payslips.CountAsync()).Should().Be(0);
        }
        finally
        {
            await Fixture.DropScratchDatabaseAsync(scratch);
        }
    }

    // ---- CRUD ----

    [Fact]
    public async Task Department_Crud_RoundTrips()
    {
        Guid id;
        await using (var db = NewContext())
        {
            var d = new Department { Name = "Engineering", Description = "Builds things" };
            db.Departments.Add(d);
            await db.SaveChangesAsync();
            id = d.Id;
            d.CreatedAt.Should().NotBe(default);
        }

        await using (var db = NewContext())
        {
            var d = await db.Departments.SingleAsync(x => x.Id == id);
            d.Name.Should().Be("Engineering");
            var created = d.CreatedAt;
            d.Name = "Platform";
            await db.SaveChangesAsync();
            d.CreatedAt.Should().Be(created);
        }

        await using (var db = NewContext())
        {
            (await db.Departments.SingleAsync(x => x.Id == id)).Name.Should().Be("Platform");
            db.Departments.Remove(await db.Departments.SingleAsync(x => x.Id == id));
            await db.SaveChangesAsync();
        }

        await using (var db = NewContext())
        {
            (await db.Departments.AnyAsync(x => x.Id == id)).Should().BeFalse();
        }
    }

    [Fact]
    public async Task Employee_Crud_RoundTripsIncludingEnumAndDates()
    {
        var emp = await _data.AddEmployeeAsync();
        await using (var db = NewContext())
        {
            var e = await db.Employees.SingleAsync(x => x.Id == emp.Id);
            e.Status.Should().Be(EmployeeStatus.Active);
            e.HireDate.Should().Be(new DateOnly(2020, 1, 1));
            e.Status = EmployeeStatus.Terminated;
            e.TerminationDate = new DateOnly(2024, 6, 30);
            await db.SaveChangesAsync();
        }

        await using (var db = NewContext())
        {
            var e = await db.Employees.SingleAsync(x => x.Id == emp.Id);
            e.Status.Should().Be(EmployeeStatus.Terminated);
            e.TerminationDate.Should().Be(new DateOnly(2024, 6, 30));
            db.Employees.Remove(e);
            await db.SaveChangesAsync();
        }

        await using (var db = NewContext())
        {
            (await db.Employees.CountAsync()).Should().Be(0);
        }
    }

    [Fact]
    public async Task Employee_TerminationBeforeHire_ViolatesCheckConstraint()
    {
        var emp = await _data.AddEmployeeAsync();
        await using var db = NewContext();
        var e = await db.Employees.SingleAsync(x => x.Id == emp.Id);
        e.TerminationDate = new DateOnly(2019, 1, 1);
        var act = () => db.SaveChangesAsync();
        var ex = await act.Should().ThrowAsync<DbUpdateException>();
        AssertDbError(ex.Which, DbErrorKind.CheckViolation);
    }

    // ---- FK / unique ----

    [Fact]
    public async Task DeleteDepartmentWithEmployees_IsRestricted_23503()
    {
        var dept = await _data.AddDepartmentAsync();
        await _data.AddEmployeeAsync(departmentId: dept.Id);

        await using var db = NewContext();
        db.Departments.Remove(await db.Departments.SingleAsync(d => d.Id == dept.Id));
        var act = () => db.SaveChangesAsync();
        var ex = await act.Should().ThrowAsync<DbUpdateException>();
        AssertDbError(ex.Which, DbErrorKind.ForeignKeyViolation);

        await using var verify = NewContext();
        (await verify.Departments.AnyAsync(d => d.Id == dept.Id)).Should().BeTrue();
    }

    [Fact]
    public async Task Employee_WithUnknownDepartment_ViolatesForeignKey_23503()
    {
        var desig = await _data.AddDesignationAsync();
        await using var db = NewContext();
        db.Employees.Add(new Employee
        {
            Code = "X1", FirstName = "A", LastName = "B", Email = "x1@example.test",
            HireDate = new DateOnly(2020, 1, 1), DepartmentId = Guid.NewGuid(), DesignationId = desig.Id,
        });
        var act = () => db.SaveChangesAsync();
        var ex = await act.Should().ThrowAsync<DbUpdateException>();
        AssertDbError(ex.Which, DbErrorKind.ForeignKeyViolation);
    }

    [Fact]
    public async Task DuplicateEmployeeEmail_Violates_23505()
    {
        var first = await _data.AddEmployeeAsync(email: "dup@example.test");
        var act = () => _data.AddEmployeeAsync(departmentId: first.DepartmentId, designationId: first.DesignationId, email: "dup@example.test");
        var ex = await act.Should().ThrowAsync<DbUpdateException>();
        AssertDbError(ex.Which, DbErrorKind.UniqueViolation);
        DbErrorClassifier.IsUniqueViolationOf(ex.Which, "email").Should().BeTrue("the violated index must be the email one");
    }

    [Fact]
    public async Task DuplicateAttendanceForEmployeeAndDate_Violates_23505()
    {
        var emp = await _data.AddEmployeeAsync();
        var date = new DateOnly(2025, 5, 5);
        await using (var db = NewContext())
        {
            db.Attendance.Add(new AttendanceRecord { EmployeeId = emp.Id, Date = date });
            await db.SaveChangesAsync();
        }

        await using (var db = NewContext())
        {
            db.Attendance.Add(new AttendanceRecord { EmployeeId = emp.Id, Date = date, Status = AttendanceStatus.Remote });
            var act = () => db.SaveChangesAsync();
            var ex = await act.Should().ThrowAsync<DbUpdateException>();
            AssertDbError(ex.Which, DbErrorKind.UniqueViolation);
        }

        // Different date is fine.
        await using (var db = NewContext())
        {
            db.Attendance.Add(new AttendanceRecord { EmployeeId = emp.Id, Date = date.AddDays(1) });
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task DuplicateLeaveBalanceForEmployeeTypeYear_Violates_23505()
    {
        var emp = await _data.AddEmployeeAsync();
        var type = await _data.AddLeaveTypeAsync();
        await _data.AddBalanceAsync(emp.Id, type.Id, 2025, 10);

        var act = () => _data.AddBalanceAsync(emp.Id, type.Id, 2025, 5);
        var ex = await act.Should().ThrowAsync<DbUpdateException>();
        AssertDbError(ex.Which, DbErrorKind.UniqueViolation);

        await _data.AddBalanceAsync(emp.Id, type.Id, 2026, 5); // other year OK
    }

    [Fact]
    public async Task Respawn_ResetsDataBetweenTests_Marker()
    {
        // Pairs with any other test inserting departments: DB must start empty.
        await using var db = NewContext();
        (await db.Departments.CountAsync()).Should().Be(0);
        (await db.Employees.CountAsync()).Should().Be(0);
        (await db.Database.GetAppliedMigrationsAsync()).Should().NotBeEmpty("Respawn must preserve migration history");
    }
}
