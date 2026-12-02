using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PeopleHub.Data.Modules.Notifications;

namespace PeopleHub.Data.Modules.Expenses;

public static class ExpensesModule
{
    /// <summary>Registers the expense service and its options. Also registers the notifications module it publishes to.</summary>
    public static IServiceCollection AddExpensesModule(this IServiceCollection services, Action<ExpenseOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddNotificationsModule();
        services.AddOptions<ExpenseOptions>();
        if (configure is not null)
        {
            services.Configure(configure);
        }
        services.TryAddScoped<IExpenseService, ExpenseService>();
        return services;
    }
}
