using Microsoft.Extensions.DependencyInjection;

namespace PeopleHub.Data.Modules.Dashboards;

public static class DashboardsModule
{
    /// <summary>Registers the scoped read-only dashboard service.</summary>
    public static IServiceCollection AddDashboardsModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<IDashboardService, DashboardService>();
        return services;
    }
}
