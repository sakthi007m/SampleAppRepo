using Microsoft.Extensions.DependencyInjection;

namespace PeopleHub.Data.Modules.Surveys;

public static class SurveysModule
{
    public static IServiceCollection AddSurveysModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<ISurveyService, SurveyService>();
        return services;
    }
}
