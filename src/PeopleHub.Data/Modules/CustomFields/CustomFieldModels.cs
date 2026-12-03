using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.CustomFields;

public sealed record CustomFieldDefinitionDto(
    Guid Id, CustomFieldEntityType EntityType, string Name, CustomFieldDataType DataType, bool IsRequired);

public sealed record CustomFieldDefinitionInput(
    CustomFieldEntityType EntityType, string Name, CustomFieldDataType DataType, bool IsRequired);

public sealed record CustomFieldValueDto(Guid FieldId, string Name, CustomFieldDataType DataType, string? Value);

/// <summary>Another field with this name already exists for the entity type (maps to 409).</summary>
public class DuplicateCustomFieldNameException : InvalidStateTransitionException
{
    public DuplicateCustomFieldNameException(CustomFieldEntityType entityType, string name)
        : base($"A custom field named '{name}' already exists for {entityType}.") { }
}

/// <summary>A value didn't parse as the field's declared data type (maps to 400).</summary>
public class InvalidCustomFieldValueException : PeopleHubDomainException
{
    public InvalidCustomFieldValueException(string fieldName, CustomFieldDataType dataType)
        : base($"Value for field '{fieldName}' is not a valid {dataType}.") { }
}
