using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using PeopleHub.Data;
using PeopleHub.Data.Providers;
using System.Text.Json.Serialization;
using PeopleHub.Api;
using PeopleHub.Api.Auth;
using PeopleHub.Api.Endpoints;
using PeopleHub.Api.Infrastructure;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console(outputTemplate:
            "[{Timestamp:HH:mm:ss} {Level:u3}] {CorrelationId} {Message:lj}{NewLine}{Exception}"));

    // Supplied via env var ConnectionStrings__PeopleHub or user-secrets; never stored in files.
    var connectionString = builder.Configuration.GetConnectionString("PeopleHub");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException(
            "Connection string 'ConnectionStrings:PeopleHub' is not configured. " +
            "Set the ConnectionStrings__PeopleHub environment variable.");
    }

    // Database:Provider (env Database__Provider): Postgres (default) or SqlServer, case-insensitive.
    var providerSetting = builder.Configuration["Database:Provider"];
    var databaseOptions = new PeopleHubDatabaseOptions
    {
        Provider = providerSetting,
        ConnectionString = connectionString,
    };
    var provider = databaseOptions.ResolveProvider(); // throws on unknown values (fail fast)
    if (string.IsNullOrWhiteSpace(providerSetting))
    {
        Log.Warning("Database:Provider is not set; defaulting to {Provider}", provider);
    }

    builder.Services.AddPeopleHubData(provider, connectionString);

    builder.Services.ConfigureHttpJsonOptions(options =>
        options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<ApiExceptionHandler>();
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo { Title = "PeopleHub API", Version = "v1" });
        options.AddBearerToSwagger();
    });
    var authOptions = builder.Services.AddPeopleHubAuth(builder.Configuration, builder.Environment);
    builder.Services.AddPeopleHubInfrastructure(builder.Configuration);
    if (authOptions.Enabled)
    {
        Log.Information("Authentication is ENABLED ({DevUsers} dev user(s) configured)", authOptions.DevUsers.Count);
    }
    else
    {
        Log.Warning("Authentication is DISABLED (Auth:Enabled=false); all endpoints are open");
    }

    var healthChecks = builder.Services.AddHealthChecks();
    if (provider == DatabaseProvider.SqlServer)
    {
        healthChecks.AddSqlServer(connectionString, name: "sqlserver", tags: new[] { "ready" });
    }
    else
    {
        healthChecks.AddNpgSql(connectionString, name: "postgres", tags: new[] { "ready" });
    }
    healthChecks.AddDbContextCheck<PeopleHubDbContext>(name: "efcore", tags: new[] { "ready" });

    var app = builder.Build();

    // Migrations only run when explicitly requested (never implicitly in production).
    var applyMigrations = string.Equals(
        Environment.GetEnvironmentVariable("APPLY_MIGRATIONS"), "true", StringComparison.OrdinalIgnoreCase);
    if (applyMigrations)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PeopleHubDbContext>();
        app.Logger.LogInformation("APPLY_MIGRATIONS=true: applying database migrations");
        db.Database.Migrate();
    }

    app.UseMiddleware<CorrelationIdMiddleware>();
    app.UseMiddleware<SecurityHeadersMiddleware>();
    app.UseExceptionHandler();
    app.UseStatusCodePages();
    app.UseSerilogRequestLogging(options =>
        options.GetLevel = (httpContext, _, ex) =>
            ex is not null || httpContext.Response.StatusCode >= 500
                ? Serilog.Events.LogEventLevel.Error
                : httpContext.Request.Path.StartsWithSegments("/health")
                    ? Serilog.Events.LogEventLevel.Debug
                    : Serilog.Events.LogEventLevel.Information);
    app.UseCors();
    app.UseRateLimiter();

    // Swagger is intentionally enabled in every environment so the API can be validated in a browser.
    app.UseSwagger();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "PeopleHub API v1"));
    app.UseAuthentication();
    app.UseAuthorization();

    app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription().AllowAnonymous();

    app.MapAuthEndpoints();
    app.MapSystemEndpoints(provider);
    app.MapPeopleHubEndpoints();
    app.MapHealthChecks("/health").AllowAnonymous();
    app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
    app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "PeopleHub.Api terminated unexpectedly");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

public partial class Program { }
