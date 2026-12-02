using Microsoft.Extensions.DependencyInjection;

namespace PeopleHub.Data.Modules.Recruitment;

public static class RecruitmentModule
{
    /// <summary>Registers the scoped job opening, candidate, application and interview services.</summary>
    public static IServiceCollection AddRecruitmentModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<IJobOpeningService, JobOpeningService>();
        services.AddScoped<ICandidateService, CandidateService>();
        services.AddScoped<IApplicationService, ApplicationService>();
        services.AddScoped<IInterviewService, InterviewService>();
        services.AddScoped<IOfferService, OfferService>();
        services.AddScoped<IOnboardingService, OnboardingService>();
        services.AddScoped<IDocumentService, DocumentService>();
        return services;
    }
}
