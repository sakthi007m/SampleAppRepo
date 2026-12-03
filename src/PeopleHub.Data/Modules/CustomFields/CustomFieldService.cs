using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.CustomFields;

/// <summary>
/// Tenant-defined extra fields on Employee, Project or Asset, stored as a generic
/// (definition, value) pair instead of a bespoke column per field per table.
/// </summary>
public interface ICustomFieldService
{
    Task<IReadOnlyList<CustomFieldDefinitionDto>> ListDefinitionsAsync(CustomFieldEntityType? entityType = null, CancellationToken ct = default);
    Task<CustomFieldDefinitionDto> DefineAsync(CustomFieldDefinitionInput input, CancellationToken ct = default);
    Task DeleteDefinitionAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<CustomFieldValueDto>> GetValuesAsync(CustomFieldEntityType entityType, Guid entityId, CancellationToken ct = default);
    Task SetValueAsync(Guid fieldId, Guid entityId, string? value, CancellationToken ct = default);
}

public sealed class CustomFieldService : ICustomFieldService
{
    private readonly PeopleHubDbContext _db;

    public CustomFieldService(PeopleHubDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<IReadOnlyList<CustomFieldDefinitionDto>> ListDefinitionsAsync(
        CustomFieldEntityType? entityType = null, CancellationToken ct = default)
    {
        IQueryable<CustomFieldDefinition> query = _db.CustomFieldDefinitions.AsNoTracking();
        if (entityType is CustomFieldEntityType type)
        {
            query = query.Where(f => f.EntityType == type);
        }
        List<CustomFieldDefinition> rows = await query.OrderBy(f => f.EntityType).ThenBy(f => f.Name).ToListAsync(ct);
        return rows.Select(ToDto).ToList();
    }

    public async Task<CustomFieldDefinitionDto> DefineAsync(CustomFieldDefinitionInput input, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 100)
        {
            throw new PeopleHubDomainException("Custom field name is required and may be at most 100 characters.");
        }
        var field = new CustomFieldDefinition
        {
            EntityType = input.EntityType, Name = input.Name.Trim(), DataType = input.DataType, IsRequired = input.IsRequired,
        };
        _db.CustomFieldDefinitions.Add(field);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrorClassifier.IsUniqueViolation(ex))
        {
            throw new DuplicateCustomFieldNameException(input.EntityType, input.Name);
        }
        return ToDto(field);
    }

    public async Task DeleteDefinitionAsync(Guid id, CancellationToken ct = default)
    {
        CustomFieldDefinition field = await _db.CustomFieldDefinitions.FirstOrDefaultAsync(f => f.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(CustomFieldDefinition), id);
        List<CustomFieldValue> values = await _db.CustomFieldValues.Where(v => v.FieldId == id).ToListAsync(ct);
        _db.CustomFieldValues.RemoveRange(values);
        _db.CustomFieldDefinitions.Remove(field);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<CustomFieldValueDto>> GetValuesAsync(
        CustomFieldEntityType entityType, Guid entityId, CancellationToken ct = default)
    {
        var rows = await (
            from def in _db.CustomFieldDefinitions.AsNoTracking()
            where def.EntityType == entityType
            join val in _db.CustomFieldValues.AsNoTracking() on new { FieldId = def.Id, EntityId = entityId }
                equals new { val.FieldId, val.EntityId } into joined
            from val in joined.DefaultIfEmpty()
            orderby def.Name
            select new CustomFieldValueDto(def.Id, def.Name, def.DataType, val == null ? null : val.Value)
        ).ToListAsync(ct);
        return rows;
    }

    public async Task SetValueAsync(Guid fieldId, Guid entityId, string? value, CancellationToken ct = default)
    {
        CustomFieldDefinition field = await _db.CustomFieldDefinitions.AsNoTracking().FirstOrDefaultAsync(f => f.Id == fieldId, ct)
            ?? throw new EntityNotFoundException(nameof(CustomFieldDefinition), fieldId);
        await RequireEntityExistsAsync(field.EntityType, entityId, ct);

        if (field.IsRequired && string.IsNullOrWhiteSpace(value))
        {
            throw new PeopleHubDomainException($"Field '{field.Name}' is required.");
        }
        if (!string.IsNullOrEmpty(value) && !IsValidForType(value, field.DataType))
        {
            throw new InvalidCustomFieldValueException(field.Name, field.DataType);
        }

        CustomFieldValue? existing = await _db.CustomFieldValues
            .FirstOrDefaultAsync(v => v.FieldId == fieldId && v.EntityId == entityId, ct);
        if (existing is null)
        {
            _db.CustomFieldValues.Add(new CustomFieldValue { FieldId = fieldId, EntityId = entityId, Value = value });
        }
        else
        {
            existing.Value = value;
        }
        await _db.SaveChangesAsync(ct);
    }

    private async Task RequireEntityExistsAsync(CustomFieldEntityType entityType, Guid entityId, CancellationToken ct)
    {
        bool exists = entityType switch
        {
            CustomFieldEntityType.Employee => await _db.Employees.AnyAsync(e => e.Id == entityId, ct),
            CustomFieldEntityType.Project => await _db.Projects.AnyAsync(p => p.Id == entityId, ct),
            CustomFieldEntityType.Asset => await _db.Assets.AnyAsync(a => a.Id == entityId, ct),
            _ => throw new ArgumentOutOfRangeException(nameof(entityType)),
        };
        if (!exists)
        {
            throw new EntityNotFoundException(entityType.ToString(), entityId);
        }
    }

    private static bool IsValidForType(string value, CustomFieldDataType dataType) => dataType switch
    {
        CustomFieldDataType.Text => true,
        CustomFieldDataType.Number => decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out _),
        CustomFieldDataType.Date => DateOnly.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
        CustomFieldDataType.Boolean => bool.TryParse(value, out _),
        _ => false,
    };

    private static CustomFieldDefinitionDto ToDto(CustomFieldDefinition f) =>
        new(f.Id, f.EntityType, f.Name, f.DataType, f.IsRequired);
}
