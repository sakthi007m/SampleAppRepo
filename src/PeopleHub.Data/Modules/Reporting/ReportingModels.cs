using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Reporting;

public sealed record ReportFilter(string Field, string Value);

public sealed record ReportDefinitionInput(
    string Name, ReportSourceModule SourceModule, IReadOnlyList<string> Fields, IReadOnlyList<ReportFilter>? Filters);

public sealed record ReportDefinitionDto(
    Guid Id, string Name, ReportSourceModule SourceModule, IReadOnlyList<string> Fields, IReadOnlyList<ReportFilter> Filters);

/// <summary>A row of report output: field name -> formatted text value, in the order the report defined.</summary>
public sealed record ReportRow(IReadOnlyList<KeyValuePair<string, string?>> Cells);

public sealed record ReportExportResult(string ContentType, string FileName, byte[] Content);

/// <summary>A selected/filtered field name is not in that source module's allowed field catalog (maps to 400).</summary>
public class UnknownReportFieldException : PeopleHubDomainException
{
    public UnknownReportFieldException(ReportSourceModule module, string field)
        : base($"'{field}' is not a field of the {module} report source.") { }
}

/// <summary>Another report with this name already exists (maps to 409).</summary>
public class DuplicateReportNameException : InvalidStateTransitionException
{
    public DuplicateReportNameException(string name) : base($"A report named '{name}' already exists.") { }
}
