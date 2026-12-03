namespace PeopleHub.Data.Entities;

/// <summary>
/// A tenant-saved report: which source module, which of that module's allowed fields, and an
/// optional set of equality filters. SelectedFieldsJson/FilterJson are plain JSON text rather than
/// child tables since both are small, always read-and-written whole, and never queried by their
/// contents.
/// </summary>
public class ReportDefinition : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public ReportSourceModule SourceModule { get; set; }

    /// <summary>JSON array of field names, e.g. ["Code","FirstName","Status"].</summary>
    public string SelectedFieldsJson { get; set; } = "[]";

    /// <summary>JSON array of {"field":"Status","value":"Active"} equality filters (AND'ed); null/empty = no filter.</summary>
    public string? FilterJson { get; set; }
}
