using PeopleHub.Data;
using PeopleHub.Data.Seed;

namespace PeopleHub.Api.Infrastructure;

/// <summary>Runs the idempotent demo data seeder once at startup when Seed:Enabled=true (default false).</summary>
public sealed class SeedHostedService : IHostedService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SeedHostedService> _logger;

    public SeedHostedService(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<SeedHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_configuration.GetValue("Seed:Enabled", false))
        {
            return;
        }

        _logger.LogInformation("Seed:Enabled=true: seeding demo data");
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PeopleHubDbContext>();
        await DemoDataSeeder.SeedAsync(db, cancellationToken);
        _logger.LogInformation("Demo data seeding finished");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
