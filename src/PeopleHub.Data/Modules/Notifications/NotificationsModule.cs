using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace PeopleHub.Data.Modules.Notifications;

public static class NotificationsModule
{
    /// <summary>Registers the notification service, the never-throwing publisher and the logging channel stub.</summary>
    public static IServiceCollection AddNotificationsModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddLogging();
        services.TryAddScoped<INotificationService, NotificationService>();
        services.TryAddScoped<INotificationPreferenceService, NotificationPreferenceService>();
        services.TryAddSingleton<INotificationPublisher, NotificationPublisher>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<INotificationChannel, LoggingNotificationChannel>());
        return services;
    }
}
