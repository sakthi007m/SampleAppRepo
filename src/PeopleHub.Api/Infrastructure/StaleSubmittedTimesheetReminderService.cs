using Microsoft.EntityFrameworkCore;
using PeopleHub.Data;
using PeopleHub.Data.Entities;

namespace PeopleHub.Api.Infrastructure;

/// <summary>
/// Periodically logs timesheets that have been Submitted for more than Jobs:StaleTimesheetDays days.
/// Disabled unless Jobs:StaleTimesheetReminder:Enabled=true. Interval: Jobs:StaleTimesheetReminder:IntervalMinutes (default 60).
/// </summary>
public sealed class StaleSubmittedTimesheetReminderService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<StaleSubmittedTimesheetReminderService> _logger;

    public StaleSubmittedTimesheetReminderService(
        IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<StaleSubmittedTimesheetReminderService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_configuration.GetValue("Jobs:StaleTimesheetReminder:Enabled", false))
        {
            return;
        }

        var intervalMinutes = Math.Max(1, _configuration.GetValue("Jobs:StaleTimesheetReminder:IntervalMinutes", 60));
        _logger.LogInformation("Stale timesheet reminder enabled; running every {IntervalMinutes} minutes", intervalMinutes);

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(intervalMinutes));
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Stale timesheet reminder run failed; will retry on next interval");
            }
        }
        while (await WaitForNextTickAsync(timer, stoppingToken));
    }

    private static async Task<bool> WaitForNextTickAsync(PeriodicTimer timer, CancellationToken token)
    {
        try
        {
            return await timer.WaitForNextTickAsync(token);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        var staleDays = Math.Max(1, _configuration.GetValue("Jobs:StaleTimesheetDays", 3));
        var cutoff = DateTimeOffset.UtcNow.AddDays(-staleDays);

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PeopleHubDbContext>();
        var stale = await db.Timesheets.AsNoTracking()
            .Where(t => t.Status == TimesheetStatus.Submitted && t.SubmittedAt != null && t.SubmittedAt < cutoff)
            .OrderBy(t => t.SubmittedAt)
            .Select(t => new { t.Id, t.EmployeeId, t.WeekStartDate, t.SubmittedAt })
            .Take(500)
            .ToListAsync(cancellationToken);

        if (stale.Count == 0)
        {
            _logger.LogInformation("No timesheets have been Submitted for more than {StaleDays} days", staleDays);
            return;
        }

        _logger.LogWarning("{Count} timesheet(s) have been awaiting approval for more than {StaleDays} days", stale.Count, staleDays);
        foreach (var item in stale)
        {
            _logger.LogWarning("Stale timesheet {TimesheetId} for employee {EmployeeId}, week {WeekStart}, submitted {SubmittedAt:u}",
                item.Id, item.EmployeeId, item.WeekStartDate, item.SubmittedAt);
        }
    }
}
