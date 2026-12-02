using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace PeopleHub.Data.Modules.Performance;

public static class PerformanceModule
{
    /// <summary>Registers the goal and review services.</summary>
    public static IServiceCollection AddPerformanceModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddScoped<IGoalService, GoalService>();
        services.TryAddScoped<IReviewService, ReviewService>();
        services.TryAddScoped<IReviewCycleService, ReviewCycleService>();
        return services;
    }
}
