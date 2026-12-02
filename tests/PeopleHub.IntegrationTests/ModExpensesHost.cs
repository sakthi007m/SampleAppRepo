using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PeopleHub.Data;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Expenses;
using PeopleHub.Data.Modules.Notifications;
using PeopleHub.Data.Modules.Performance;

namespace PeopleHub.IntegrationTests;

/// <summary>Records every delivery; optionally throws to prove channel failures never reach callers.</summary>
public sealed class ModRecordingChannel : INotificationChannel
{
    private readonly List<NotificationDelivery> _deliveries = new();

    public bool Throw { get; set; }

    public string Name => "recording";

    public NotificationChannelKind Kind { get; set; } = NotificationChannelKind.InApp;

    public IReadOnlyList<NotificationDelivery> Deliveries
    {
        get { lock (_deliveries) { return _deliveries.ToList(); } }
    }

    public Task DeliverAsync(NotificationDelivery delivery, CancellationToken cancellationToken = default)
    {
        lock (_deliveries) { _deliveries.Add(delivery); }
        if (Throw) throw new InvalidOperationException("channel failure for test");
        return Task.CompletedTask;
    }
}

/// <summary>A service provider wired like the API (data + module registrations) over the shared test database.</summary>
public sealed class ModExpensesHost : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly TestData _data;

    public ModExpensesHost(DatabaseFixture fixture, Action<ExpenseOptions>? configure = null)
    {
        Channel = new ModRecordingChannel();
        _data = new TestData(fixture);
        var services = new ServiceCollection();
        services.AddPeopleHubData(fixture.Provider, fixture.ConnectionString);
        services.AddExpensesModule(configure);
        services.AddPerformanceModule();
        services.AddSingleton<INotificationChannel>(Channel);
        _provider = services.BuildServiceProvider();
    }

    public ModRecordingChannel Channel { get; }

    /// <summary>Runs <paramref name="action"/> in its own DI scope (own DbContext), like one HTTP request.</summary>
    public async Task<TResult> RunAsync<TService, TResult>(Func<TService, Task<TResult>> action) where TService : notnull
    {
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public Task RunAsync<TService>(Func<TService, Task> action) where TService : notnull
        => RunAsync<TService, bool>(async service => { await action(service); return true; });

    public async Task<Employee> AddManagerAsync()
    {
        await using PeopleHubDbContext db = _provider.CreateScope().ServiceProvider.GetRequiredService<PeopleHubDbContext>();
        var designation = new Designation { Title = "Manager " + Guid.NewGuid(), Level = 4 };
        db.Designations.Add(designation);
        await db.SaveChangesAsync();
        return await _data.AddEmployeeAsync(designationId: designation.Id);
    }

    public Task<Employee> AddEmployeeAsync(Guid? managerId = null, EmployeeStatus status = EmployeeStatus.Active)
        => AddWithManagerAsync(managerId, status);

    private async Task<Employee> AddWithManagerAsync(Guid? managerId, EmployeeStatus status)
    {
        Employee employee = await _data.AddEmployeeAsync(status: status);
        if (managerId is null)
        {
            return employee;
        }
        await using PeopleHubDbContext db = _provider.CreateScope().ServiceProvider.GetRequiredService<PeopleHubDbContext>();
        Employee tracked = await db.Employees.FirstAsync(e => e.Id == employee.Id);
        tracked.ManagerId = managerId;
        await db.SaveChangesAsync();
        return tracked;
    }

    public async Task<TResult> QueryAsync<TResult>(Func<PeopleHubDbContext, Task<TResult>> query)
    {
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<PeopleHubDbContext>());
    }

    public void Dispose() => _provider.Dispose();
}
