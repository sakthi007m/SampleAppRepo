using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace PeopleHub.Data.Modules.Offboarding;

public static class OffboardingModule
{
    public static IServiceCollection AddOffboardingModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IOffboardingService, OffboardingService>();
        return services;
    }
}
