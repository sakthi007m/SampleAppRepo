using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Configurations;

internal static class SqlTypes
{
    public const string Money = "numeric(18,2)";
    public const string Rate = "numeric(9,4)";
    public const string Days = "numeric(6,2)";
    public const string Hours = "numeric(6,2)";
    public const string Json = "nvarchar(max)";
}

internal static class ConfigurationExtensions
{
    /// <summary>
    /// Configures the Guid key (client-generated), required CreatedAt, and the tenant FK/index
    /// every tenant-scoped entity needs. Centralizing this here means a new entity gets correct
    /// multi-tenant plumbing just by calling ConfigureBase() like every other entity already does.
    /// </summary>
    public static EntityTypeBuilder<T> ConfigureBase<T>(this EntityTypeBuilder<T> builder)
        where T : Entity
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.TenantId).IsRequired();
        builder.HasIndex(x => x.TenantId);
        builder.ForeignKey<T, Tenant>(x => x.TenantId);
        return builder;
    }

    /// <summary>Configures the Guid key and required CreatedAt for a non-tenant-scoped entity
    /// (Tenant itself, and the global Permission catalog).</summary>
    public static EntityTypeBuilder<T> ConfigureGlobalBase<T>(this EntityTypeBuilder<T> builder)
        where T : GlobalEntity
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.CreatedAt).IsRequired();
        return builder;
    }

    /// <summary>Required (or optional, if the FK is nullable) FK with Restrict delete and no navigations.</summary>
    public static EntityTypeBuilder<T> ForeignKey<T, TPrincipal>(
        this EntityTypeBuilder<T> builder,
        Expression<Func<T, object?>> foreignKey)
        where T : class
        where TPrincipal : class
    {
        builder.HasOne<TPrincipal>()
            .WithMany()
            .HasForeignKey(foreignKey)
            .OnDelete(DeleteBehavior.Restrict);
        return builder;
    }

    /// <summary>Stores an enum as a short string.</summary>
    public static EntityTypeBuilder<T> StringEnum<T, TEnum>(
        this EntityTypeBuilder<T> builder,
        Expression<Func<T, TEnum>> property)
        where T : class
        where TEnum : struct, Enum
    {
        builder.Property(property).HasConversion<string>().HasMaxLength(30).IsRequired();
        return builder;
    }
}
