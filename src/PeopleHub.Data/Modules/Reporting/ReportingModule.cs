using Microsoft.Extensions.DependencyInjection;

namespace PeopleHub.Data.Modules.Reporting;

public static class ReportingModule
{
    public static IServiceCollection AddReportingModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<IReportingService, ReportingService>();
        return services;
    }
}
