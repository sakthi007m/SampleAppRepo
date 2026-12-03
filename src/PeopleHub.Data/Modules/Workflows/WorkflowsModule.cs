using Microsoft.Extensions.DependencyInjection;

namespace PeopleHub.Data.Modules.Workflows;

public static class WorkflowsModule
{
    public static IServiceCollection AddWorkflowsModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<IWorkflowEngine, WorkflowEngine>();
        return services;
    }
}
