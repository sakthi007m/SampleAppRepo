using Microsoft.Extensions.DependencyInjection;

namespace PeopleHub.Data.Modules.CustomFields;

public static class CustomFieldsModule
{
    public static IServiceCollection AddCustomFieldsModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<ICustomFieldService, CustomFieldService>();
        return services;
    }
}
