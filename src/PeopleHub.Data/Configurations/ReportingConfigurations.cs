using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Configurations;

public sealed class ReportDefinitionConfiguration : IEntityTypeConfiguration<ReportDefinition>
{
    public void Configure(EntityTypeBuilder<ReportDefinition> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.Property(x => x.SelectedFieldsJson).HasColumnType(SqlTypes.Json).IsRequired();
        builder.Property(x => x.FilterJson).HasColumnType(SqlTypes.Json);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.SourceModule);

        builder.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
    }
}
