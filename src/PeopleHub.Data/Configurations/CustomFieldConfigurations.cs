using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Configurations;

public sealed class CustomFieldDefinitionConfiguration : IEntityTypeConfiguration<CustomFieldDefinition>
{
    public void Configure(EntityTypeBuilder<CustomFieldDefinition> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.EntityType);
        builder.StringEnum(x => x.DataType);

        builder.HasIndex(x => new { x.TenantId, x.EntityType, x.Name }).IsUnique();
    }
}

public sealed class CustomFieldValueConfiguration : IEntityTypeConfiguration<CustomFieldValue>
{
    public void Configure(EntityTypeBuilder<CustomFieldValue> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Value).HasMaxLength(2000);
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => new { x.FieldId, x.EntityId }).IsUnique();

        builder.ForeignKey<CustomFieldValue, CustomFieldDefinition>(x => x.FieldId);
    }
}
