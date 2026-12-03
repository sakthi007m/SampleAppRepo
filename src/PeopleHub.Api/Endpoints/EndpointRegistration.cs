using PeopleHub.Api.Endpoints.Modules;

namespace PeopleHub.Api.Endpoints;

public static class EndpointRegistration
{
    /// <summary>Maps every PeopleHub REST endpoint group.</summary>
    public static WebApplication MapPeopleHubEndpoints(this WebApplication app)
    {
        app.MapIdentityEndpoints();
        app.MapReferenceDataEndpoints();
        app.MapTimesheetEndpoints();
        app.MapLeaveEndpoints();
        app.MapPayrollEndpoints();
        app.MapAssetEndpoints();
        app.MapAuditLogEndpoints();
        app.MapAttendanceEndpoints();
        app.MapTaskEndpoints();
        app.MapExpenseEndpoints();
        app.MapPerformanceEndpoints();
        app.MapNotificationEndpoints();
        app.MapRecruitmentEndpoints();
        app.MapDashboardEndpoints();
        app.MapCustomFieldEndpoints();
        app.MapWorkflowEndpoints();
        app.MapReportingEndpoints();
        app.MapBenefitsEndpoints();
        app.MapHelpdeskEndpoints();
        app.MapSurveyEndpoints();
        app.MapOffboardingEndpoints();
        app.MapWebhookEndpoints();
        return app;
    }
}
