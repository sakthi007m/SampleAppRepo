using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Modules.Reporting;

/// <summary>
/// The fixed, explicit allow-list of fields each report source exposes. Deliberately not a
/// reflection-based "any property" picker: an explicit catalog can't be used to read a column that
/// was never meant to be reportable (e.g. PasswordHash), and every field name here is one the
/// service's switch statements know how to both filter on and project.
/// </summary>
internal static class ReportFieldCatalog
{
    public static readonly IReadOnlyDictionary<ReportSourceModule, IReadOnlyList<string>> Fields =
        new Dictionary<ReportSourceModule, IReadOnlyList<string>>
        {
            [ReportSourceModule.Employees] = new[]
            {
                "Code", "FirstName", "LastName", "Email", "Status", "DepartmentId", "DesignationId", "HireDate", "TerminationDate",
            },
            [ReportSourceModule.Attendance] = new[] { "EmployeeId", "Date", "Status", "CheckIn", "CheckOut" },
            [ReportSourceModule.Leave] = new[] { "EmployeeId", "LeaveTypeId", "StartDate", "EndDate", "Days", "Status" },
            [ReportSourceModule.Expenses] = new[] { "EmployeeId", "Category", "Amount", "Currency", "Status", "ExpenseDate" },
            [ReportSourceModule.Payroll] = new[] { "PeriodStart", "PeriodEnd", "Status", "TotalGross", "TotalNet" },
            [ReportSourceModule.Performance] = new[] { "EmployeeId", "ReviewerId", "PeriodStart", "PeriodEnd", "Rating", "Status" },
        };

    public static void ValidateFields(ReportSourceModule module, IEnumerable<string> fields)
    {
        var allowed = Fields[module];
        foreach (var field in fields)
        {
            if (!allowed.Contains(field))
            {
                throw new UnknownReportFieldException(module, field);
            }
        }
    }
}
