using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PeopleHub.Data.Interceptors;
using PeopleHub.Data.Providers;

namespace PeopleHub.Data;

public static class DependencyInjection
{
    /// <summary>Registers a pooled PeopleHubDbContext backed by PostgreSQL with snake_case naming.</summary>
    public static IServiceCollection AddPeopleHubData(this IServiceCollection services, string connectionString)
        => services.AddPeopleHubData(DatabaseProvider.Postgres, connectionString);

    /// <summary>Registers a pooled PeopleHubDbContext for the chosen provider with snake_case naming.</summary>
    public static IServiceCollection AddPeopleHubData(
        this IServiceCollection services, DatabaseProvider provider, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (!Enum.IsDefined(provider))
        {
            throw new ArgumentOutOfRangeException(nameof(provider), provider, "Unknown database provider.");
        }
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                $"AddPeopleHubData requires a non-empty {provider} connection string.", nameof(connectionString));
        }

        // TryAdd so an API-provided ICurrentActor registered before or after this call can take precedence.
        services.TryAddSingleton<ICurrentActor, SystemActor>();
        services.TryAddSingleton<AuditSaveChangesInterceptor>();

        services.AddDbContextPool<PeopleHubDbContext>((serviceProvider, options) =>
        {
            ConfigurePeopleHubOptions(options, provider, connectionString);
            options.AddInterceptors(serviceProvider.GetRequiredService<AuditSaveChangesInterceptor>());
        });

        Services.ServiceCollectionExtensions.AddPeopleHubServices(services);

        return services;
    }

    /// <summary>Registers data services from options; unset Provider means Postgres, unknown values throw.</summary>
    public static IServiceCollection AddPeopleHubData(this IServiceCollection services, PeopleHubDatabaseOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return services.AddPeopleHubData(options.ResolveProvider(), options.ConnectionString ?? string.Empty);
    }

    /// <summary>Applies the provider, migrations assembly, model cache key and naming settings shared by runtime and design time.</summary>
    public static DbContextOptionsBuilder ConfigurePeopleHubOptions(
        DbContextOptionsBuilder options, DatabaseProvider provider, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.ReplaceService<IModelCacheKeyFactory, ProviderModelCacheKeyFactory>();
        if (provider == DatabaseProvider.SqlServer)
        {
            options.UseSqlServer(
                connectionString,
                sql => sql.MigrationsAssembly("PeopleHub.Data.Migrations.SqlServer"));
        }
        else
        {
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsAssembly("PeopleHub.Data.Migrations.Postgres"));
        }
        options.UseSnakeCaseNamingConvention();
        return options;
    }
}
