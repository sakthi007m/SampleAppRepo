using System.Text;
using ClosedXML.Excel;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using PeopleHub.Data;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Reporting;
using Xunit;

namespace PeopleHub.IntegrationTests;

/// <summary>
/// ReportingService builds its rows straight from each entity directly (not through the live
/// dashboard endpoints), so these tests assert row shape/count against data seeded here rather
/// than against a dashboard response - the point is the same: exported rows must match what's
/// really in the database, field-for-field.
/// </summary>
public sealed class ReportingTests : DatabaseTestBase, IDisposable
{
    private readonly TestData _data;
    private readonly ServiceProvider _services;

    public ReportingTests(DatabaseFixture fixture) : base(fixture)
    {
        _data = new TestData(fixture);
        var collection = new ServiceCollection();
        collection.AddPeopleHubData(fixture.ConnectionString);
        _services = collection.BuildServiceProvider();
    }

    public void Dispose() => _services.Dispose();

    private IReportingService Service => _services.GetRequiredService<IReportingService>();

    [Fact]
    public void FieldCatalog_ListsAllSixSourceModules()
    {
        var catalog = Service.GetFieldCatalog();
        catalog.Keys.Should().BeEquivalentTo(new[]
        {
            ReportSourceModule.Employees, ReportSourceModule.Attendance, ReportSourceModule.Leave,
            ReportSourceModule.Expenses, ReportSourceModule.Payroll, ReportSourceModule.Performance,
        });
        catalog[ReportSourceModule.Employees].Should().Contain("Code").And.Contain("Status");
    }

    [Fact]
    public async Task CreateAsync_RejectsAFieldNotInTheCatalog()
    {
        var invalid = () => Service.CreateAsync(new ReportDefinitionInput(
            "Bad report", ReportSourceModule.Employees, new[] { "PasswordHash" }, null));
        await invalid.Should().ThrowAsync<UnknownReportFieldException>();
    }

    [Fact]
    public async Task ExportAsync_Csv_RowCountAndValuesMatchTheDatabase()
    {
        var department = await _data.AddDepartmentAsync();
        var active = await _data.AddEmployeeAsync(department.Id, status: EmployeeStatus.Active);
        var terminated = await _data.AddEmployeeAsync(department.Id, status: EmployeeStatus.Terminated);

        var report = await Service.CreateAsync(new ReportDefinitionInput(
            "Active employees " + Guid.NewGuid(), ReportSourceModule.Employees,
            new[] { "Code", "Status" }, new[] { new ReportFilter("Status", "Active") }));

        var result = await Service.ExportAsync(report.Id, ReportExportFormat.Csv);
        result.ContentType.Should().Be("text/csv");

        string csv = Encoding.UTF8.GetString(result.Content);
        var lines = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        lines[0].Should().Be("Code,Status");
        lines.Should().HaveCount(2, "exactly one Active employee matches the filter, plus the header row");
        lines[1].Should().Be($"{active.Code},Active");
        csv.Should().NotContain(terminated.Code, "the filter must exclude the Terminated employee");
    }

    [Fact]
    public async Task ExportAsync_Xlsx_ProducesAReadableWorkbookWithTheSelectedColumns()
    {
        var department = await _data.AddDepartmentAsync();
        var employee = await _data.AddEmployeeAsync(department.Id);

        var report = await Service.CreateAsync(new ReportDefinitionInput(
            "All employees " + Guid.NewGuid(), ReportSourceModule.Employees,
            new[] { "Code", "FirstName", "LastName" }, null));

        var result = await Service.ExportAsync(report.Id, ReportExportFormat.Xlsx);
        result.ContentType.Should().Be("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");

        using var workbook = new XLWorkbook(new MemoryStream(result.Content));
        var sheet = workbook.Worksheet(1);
        sheet.Cell(1, 1).GetString().Should().Be("Code");
        sheet.Cell(1, 2).GetString().Should().Be("FirstName");
        sheet.Cell(1, 3).GetString().Should().Be("LastName");

        var codes = Enumerable.Range(2, sheet.LastRowUsed()!.RowNumber() - 1)
            .Select(row => sheet.Cell(row, 1).GetString())
            .ToList();
        codes.Should().Contain(employee.Code);
    }

    [Fact]
    public async Task DuplicateReportName_Conflicts()
    {
        string name = "Dup report " + Guid.NewGuid();
        await Service.CreateAsync(new ReportDefinitionInput(name, ReportSourceModule.Employees, new[] { "Code" }, null));

        var duplicate = () => Service.CreateAsync(new ReportDefinitionInput(name, ReportSourceModule.Employees, new[] { "Status" }, null));
        await duplicate.Should().ThrowAsync<DuplicateReportNameException>();
    }
}
