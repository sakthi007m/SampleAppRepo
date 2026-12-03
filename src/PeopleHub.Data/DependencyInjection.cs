using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PeopleHub.Data.Interceptors;
using PeopleHub.Data.Providers;

namespace PeopleHub.Data;

public static class DependencyInjection
{
    /// <summary>Registers a pooled PeopleHubDbContext backed by SQL Server with snake_case naming.</summary>
    public static IServiceCollection AddPeopleHubData(this IServiceCollection services, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "AddPeopleHubData requires a non-empty connection string.", nameof(connectionString));
        }

        // TryAdd so an API-provided ICurrentActor/ICurrentTenantService registered before or after
        // this call can take precedence.
        services.TryAddSingleton<ICurrentActor, SystemActor>();
        services.TryAddSingleton<ICurrentTenantService, NullCurrentTenantService>();
        services.TryAddSingleton<AuditSaveChangesInterceptor>();

        services.AddDbContextPool<PeopleHubDbContext>((serviceProvider, options) =>
        {
            ConfigurePeopleHubOptions(options, connectionString);
            options.AddInterceptors(serviceProvider.GetRequiredService<AuditSaveChangesInterceptor>());
        });

        Services.ServiceCollectionExtensions.AddPeopleHubServices(services);

        return services;
    }

    /// <summary>Registers data services from options.</summary>
    public static IServiceCollection AddPeopleHubData(this IServiceCollection services, PeopleHubDatabaseOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return services.AddPeopleHubData(options.ConnectionString ?? string.Empty);
    }

    /// <summary>Applies the SQL Server provider, migrations assembly and naming settings shared by runtime and design time.</summary>
    public static DbContextOptionsBuilder ConfigurePeopleHubOptions(
        DbContextOptionsBuilder options, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.UseSqlServer(
            connectionString,
            sql => sql.MigrationsAssembly("PeopleHub.Data.Migrations.SqlServer"));
        options.UseSnakeCaseNamingConvention();
        return options;
    }
}
