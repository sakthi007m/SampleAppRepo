using Microsoft.Extensions.DependencyInjection;

namespace PeopleHub.Data.Modules.Benefits;

public static class BenefitsModule
{
    public static IServiceCollection AddBenefitsModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<IBenefitsService, BenefitsService>();
        return services;
    }
}
