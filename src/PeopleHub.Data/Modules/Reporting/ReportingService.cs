using System.Globalization;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Reporting;

/// <summary>
/// Saves report definitions (source module + selected fields + simple equality filters) and
/// exports them on demand as CSV or Excel. Reuses the existing entities directly via a fixed field
/// catalog (ReportFieldCatalog) rather than a generic dynamic query engine - safe (no arbitrary
/// column/SQL exposure) and enough for "pick fields, filter, export" without a new query language.
/// Scheduled/emailed reports are out of scope - see docs/roadmap-and-risks.md.
/// </summary>
public interface IReportingService
{
    IReadOnlyDictionary<ReportSourceModule, IReadOnlyList<string>> GetFieldCatalog();
    Task<IReadOnlyList<ReportDefinitionDto>> ListAsync(CancellationToken ct = default);
    Task<ReportDefinitionDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<ReportDefinitionDto> CreateAsync(ReportDefinitionInput input, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
    Task<ReportExportResult> ExportAsync(Guid id, ReportExportFormat format, CancellationToken ct = default);
}

public sealed class ReportingService : IReportingService
{
    private readonly PeopleHubDbContext _db;

    public ReportingService(PeopleHubDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    public IReadOnlyDictionary<ReportSourceModule, IReadOnlyList<string>> GetFieldCatalog() => ReportFieldCatalog.Fields;

    public async Task<IReadOnlyList<ReportDefinitionDto>> ListAsync(CancellationToken ct = default)
    {
        List<ReportDefinition> rows = await _db.ReportDefinitions.AsNoTracking().OrderBy(r => r.Name).ToListAsync(ct);
        return rows.Select(ToDto).ToList();
    }

    public async Task<ReportDefinitionDto> GetAsync(Guid id, CancellationToken ct = default) =>
        ToDto(await _db.ReportDefinitions.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(ReportDefinition), id));

    public async Task<ReportDefinitionDto> CreateAsync(ReportDefinitionInput input, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 150)
        {
            throw new PeopleHubDomainException("Report name is required and may be at most 150 characters.");
        }
        if (input.Fields is null || input.Fields.Count == 0)
        {
            throw new PeopleHubDomainException("A report needs at least one field.");
        }
        ReportFieldCatalog.ValidateFields(input.SourceModule, input.Fields);
        var filters = input.Filters ?? new List<ReportFilter>();
        ReportFieldCatalog.ValidateFields(input.SourceModule, filters.Select(f => f.Field));

        var definition = new ReportDefinition
        {
            Name = input.Name.Trim(),
            SourceModule = input.SourceModule,
            SelectedFieldsJson = JsonSerializer.Serialize(input.Fields),
            FilterJson = filters.Count == 0 ? null : JsonSerializer.Serialize(filters),
        };
        _db.ReportDefinitions.Add(definition);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrorClassifier.IsUniqueViolation(ex))
        {
            throw new DuplicateReportNameException(input.Name);
        }
        return ToDto(definition);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        ReportDefinition definition = await _db.ReportDefinitions.FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(ReportDefinition), id);
        _db.ReportDefinitions.Remove(definition);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<ReportExportResult> ExportAsync(Guid id, ReportExportFormat format, CancellationToken ct = default)
    {
        ReportDefinition definition = await _db.ReportDefinitions.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(ReportDefinition), id);
        var fields = JsonSerializer.Deserialize<List<string>>(definition.SelectedFieldsJson) ?? new();
        var filters = string.IsNullOrWhiteSpace(definition.FilterJson)
            ? new List<ReportFilter>()
            : JsonSerializer.Deserialize<List<ReportFilter>>(definition.FilterJson) ?? new();

        List<ReportRow> rows = definition.SourceModule switch
        {
            ReportSourceModule.Employees => await BuildRowsAsync(_db.Employees.AsNoTracking(), fields, filters, EmployeeFieldValue, ct),
            ReportSourceModule.Attendance => await BuildRowsAsync(_db.Attendance.AsNoTracking(), fields, filters, AttendanceFieldValue, ct),
            ReportSourceModule.Leave => await BuildRowsAsync(_db.LeaveRequests.AsNoTracking(), fields, filters, LeaveFieldValue, ct),
            ReportSourceModule.Expenses => await BuildRowsAsync(_db.Expenses.AsNoTracking(), fields, filters, ExpenseFieldValue, ct),
            ReportSourceModule.Payroll => await BuildRowsAsync(_db.PayrollRuns.AsNoTracking(), fields, filters, PayrollRunFieldValue, ct),
            ReportSourceModule.Performance => await BuildRowsAsync(_db.PerformanceReviews.AsNoTracking(), fields, filters, PerformanceReviewFieldValue, ct),
            _ => throw new ArgumentOutOfRangeException(nameof(definition.SourceModule)),
        };

        string safeName = string.Concat(definition.Name.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_')).TrimEnd('.');
        if (safeName.Length == 0) safeName = "report";

        return format switch
        {
            ReportExportFormat.Csv => new ReportExportResult("text/csv", $"{safeName}.csv", ToCsv(fields, rows)),
            ReportExportFormat.Xlsx => new ReportExportResult(
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{safeName}.xlsx", ToXlsx(fields, rows)),
            _ => throw new ArgumentOutOfRangeException(nameof(format)),
        };
    }

    // ---- per-source query + filter + field extraction --------------------------------------

    private static async Task<List<ReportRow>> BuildRowsAsync<TEntity>(
        IQueryable<TEntity> query, IReadOnlyList<string> fields, IReadOnlyList<ReportFilter> filters,
        Func<TEntity, string, string?> fieldValue, CancellationToken ct)
        where TEntity : class
    {
        List<TEntity> entities = await query.ToListAsync(ct);
        var filtered = entities.Where(e => filters.All(f =>
            string.Equals(fieldValue(e, f.Field), f.Value, StringComparison.OrdinalIgnoreCase)));
        return filtered
            .Select(e => new ReportRow(fields.Select(f => new KeyValuePair<string, string?>(f, fieldValue(e, f))).ToList()))
            .ToList();
    }

    private static string? EmployeeFieldValue(Employee e, string field) => field switch
    {
        "Code" => e.Code,
        "FirstName" => e.FirstName,
        "LastName" => e.LastName,
        "Email" => e.Email,
        "Status" => e.Status.ToString(),
        "DepartmentId" => e.DepartmentId.ToString(),
        "DesignationId" => e.DesignationId.ToString(),
        "HireDate" => e.HireDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        "TerminationDate" => e.TerminationDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        _ => null,
    };

    private static string? AttendanceFieldValue(AttendanceRecord a, string field) => field switch
    {
        "EmployeeId" => a.EmployeeId.ToString(),
        "Date" => a.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        "Status" => a.Status.ToString(),
        "CheckIn" => a.CheckIn?.ToString("O", CultureInfo.InvariantCulture),
        "CheckOut" => a.CheckOut?.ToString("O", CultureInfo.InvariantCulture),
        _ => null,
    };

    private static string? LeaveFieldValue(LeaveRequest r, string field) => field switch
    {
        "EmployeeId" => r.EmployeeId.ToString(),
        "LeaveTypeId" => r.LeaveTypeId.ToString(),
        "StartDate" => r.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        "EndDate" => r.EndDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        "Days" => r.Days.ToString(CultureInfo.InvariantCulture),
        "Status" => r.Status.ToString(),
        _ => null,
    };

    private static string? ExpenseFieldValue(Expense e, string field) => field switch
    {
        "EmployeeId" => e.EmployeeId.ToString(),
        "Category" => e.Category,
        "Amount" => e.Amount.ToString(CultureInfo.InvariantCulture),
        "Currency" => e.Currency,
        "Status" => e.Status.ToString(),
        "ExpenseDate" => e.ExpenseDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        _ => null,
    };

    private static string? PayrollRunFieldValue(PayrollRun p, string field) => field switch
    {
        "PeriodStart" => p.PeriodStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        "PeriodEnd" => p.PeriodEnd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        "Status" => p.Status.ToString(),
        "TotalGross" => p.TotalGross.ToString(CultureInfo.InvariantCulture),
        "TotalNet" => p.TotalNet.ToString(CultureInfo.InvariantCulture),
        _ => null,
    };

    private static string? PerformanceReviewFieldValue(PerformanceReview r, string field) => field switch
    {
        "EmployeeId" => r.EmployeeId.ToString(),
        "ReviewerId" => r.ReviewerId.ToString(),
        "PeriodStart" => r.PeriodStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        "PeriodEnd" => r.PeriodEnd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        "Rating" => r.Rating?.ToString(CultureInfo.InvariantCulture),
        "Status" => r.Status.ToString(),
        _ => null,
    };

    // ---- export formats ----------------------------------------------------------------------

    private static byte[] ToCsv(IReadOnlyList<string> fields, IReadOnlyList<ReportRow> rows)
    {
        var sb = new StringBuilder();
        sb.Append(string.Join(',', fields.Select(Cell))).Append("\r\n");
        foreach (var row in rows)
        {
            sb.Append(string.Join(',', row.Cells.Select(c => Cell(c.Value ?? string.Empty)))).Append("\r\n");
        }
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    // Quotes per RFC 4180 and neutralises spreadsheet formula injection.
    private static string Cell(string value)
    {
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0])) value = "'" + value;
        return value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }

    private static byte[] ToXlsx(IReadOnlyList<string> fields, IReadOnlyList<ReportRow> rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Report");
        for (int col = 0; col < fields.Count; col++)
        {
            sheet.Cell(1, col + 1).Value = fields[col];
            sheet.Cell(1, col + 1).Style.Font.Bold = true;
        }
        for (int row = 0; row < rows.Count; row++)
        {
            var cells = rows[row].Cells;
            for (int col = 0; col < cells.Count; col++)
            {
                // Spreadsheet formula injection: a leading =/+/-/@ is neutralised by forcing text.
                sheet.Cell(row + 2, col + 1).SetValue(cells[col].Value ?? string.Empty);
            }
        }
        sheet.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static ReportDefinitionDto ToDto(ReportDefinition d) => new(
        d.Id, d.Name, d.SourceModule,
        JsonSerializer.Deserialize<List<string>>(d.SelectedFieldsJson) ?? new(),
        string.IsNullOrWhiteSpace(d.FilterJson) ? new() : JsonSerializer.Deserialize<List<ReportFilter>>(d.FilterJson) ?? new());
}
