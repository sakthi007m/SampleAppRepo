using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace PeopleHub.Data.Modules.Webhooks;

public static class WebhooksModule
{
    public const string HttpClientName = "webhooks";

    public static IServiceCollection AddWebhooksModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<WebhookChannel>();
        services.TryAddSingleton<IDomainEventPublisher, DomainEventPublisher>();
        services.AddScoped<IWebhookService, WebhookService>();
        services.AddHttpClient(HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(10));
        return services;
    }
}
