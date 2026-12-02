using Microsoft.Extensions.DependencyInjection;
using PeopleHub.Data.Modules.Attendance;
using PeopleHub.Data.Modules.Dashboards;
using PeopleHub.Data.Modules.Expenses;
using PeopleHub.Data.Modules.Notifications;
using PeopleHub.Data.Modules.Performance;
using PeopleHub.Data.Modules.Recruitment;
using PeopleHub.Data.Modules.Tasks;

namespace PeopleHub.Data.Services;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers the scoped leave, payroll, asset and timesheet services.</summary>
    public static IServiceCollection AddPeopleHubServices(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<ILeaveService, LeaveService>();
        services.AddScoped<IPayrollService, PayrollService>();
        services.AddScoped<IAssetService, AssetService>();
        services.AddScoped<ITimesheetService, TimesheetService>();
        services.AddAttendanceModule();
        services.AddTasksModule();
        services.AddExpensesModule(); // also registers notifications; AddNotificationsModule is idempotent
        services.AddNotificationsModule();
        services.AddPerformanceModule();
        services.AddRecruitmentModule();
        services.AddDashboardsModule();
        return services;
    }
}
