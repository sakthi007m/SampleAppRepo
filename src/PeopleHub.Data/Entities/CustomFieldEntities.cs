namespace PeopleHub.Data.Entities;

/// <summary>A tenant-defined extra field on Employee, Project or Asset.</summary>
public class CustomFieldDefinition : AuditableEntity
{
    public CustomFieldEntityType EntityType { get; set; }
    public string Name { get; set; } = string.Empty;
    public CustomFieldDataType DataType { get; set; }
    public bool IsRequired { get; set; }
}

/// <summary>One field's value on one record. Stored as text and parsed per DataType; a generic
/// pair reused across every entity type rather than a bespoke column per field per table.</summary>
public class CustomFieldValue : AuditableEntity
{
    public Guid FieldId { get; set; }

    /// <summary>The Employee/Project/Asset row this value belongs to.</summary>
    public Guid EntityId { get; set; }

    public string? Value { get; set; }
}
