using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Configurations;

public sealed class HelpdeskCaseConfiguration : IEntityTypeConfiguration<HelpdeskCase>
{
    public void Configure(EntityTypeBuilder<HelpdeskCase> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Subject).HasMaxLength(250).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(4000);
        builder.Property(x => x.Category).HasMaxLength(100).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Priority);
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.RequesterId);
        builder.HasIndex(x => x.AssigneeId);

        builder.ForeignKey<HelpdeskCase, Employee>(x => x.RequesterId);
        builder.ForeignKey<HelpdeskCase, Employee>(x => x.AssigneeId);
    }
}

public sealed class HelpdeskCaseCommentConfiguration : IEntityTypeConfiguration<HelpdeskCaseComment>
{
    public void Configure(EntityTypeBuilder<HelpdeskCaseComment> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Body).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => x.CaseId);

        builder.ForeignKey<HelpdeskCaseComment, HelpdeskCase>(x => x.CaseId);
        builder.ForeignKey<HelpdeskCaseComment, Employee>(x => x.AuthorId);
    }
}
