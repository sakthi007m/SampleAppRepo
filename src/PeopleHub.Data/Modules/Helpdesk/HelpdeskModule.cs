using Microsoft.Extensions.DependencyInjection;

namespace PeopleHub.Data.Modules.Helpdesk;

public static class HelpdeskModule
{
    public static IServiceCollection AddHelpdeskModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<IHelpdeskService, HelpdeskService>();
        return services;
    }
}
