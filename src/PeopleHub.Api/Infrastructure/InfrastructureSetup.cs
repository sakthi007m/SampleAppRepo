using System.Reflection;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using PeopleHub.Data.Providers;

namespace PeopleHub.Api.Infrastructure;

public static class InfrastructureSetup
{
    private static readonly DateTimeOffset StartedAt = DateTimeOffset.UtcNow;

    /// <summary>Rate limiting (RateLimiting:Enabled, PermitLimit, WindowSeconds) and CORS (Cors:AllowedOrigins).</summary>
    public static IServiceCollection AddPeopleHubInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var rateLimiting = configuration.GetSection("RateLimiting");
        var rateLimitEnabled = rateLimiting.GetValue("Enabled", true);
        var permitLimit = Math.Max(1, rateLimiting.GetValue("PermitLimit", 100));
        var window = TimeSpan.FromSeconds(Math.Max(1, rateLimiting.GetValue("WindowSeconds", 60)));

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                if (!rateLimitEnabled || context.Request.Path.StartsWithSegments("/health"))
                {
                    return RateLimitPartition.GetNoLimiter("unlimited");
                }
                var client = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(client, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = window,
                    QueueLimit = 0,
                    AutoReplenishment = true,
                });
            });
            limiter.OnRejected = async (context, token) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString();
                }
                var problems = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await problems.TryWriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails = { Status = 429, Title = "Too many requests", Detail = "Rate limit exceeded. Retry later." },
                });
            };
        });

        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
        services.AddCors(cors => cors.AddDefaultPolicy(policy =>
        {
            if (origins.Length > 0)
            {
                policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()
                      .WithExposedHeaders(CorrelationIdMiddleware.HeaderName);
            }
        }));

        services.AddHostedService<SeedHostedService>();
        services.AddHostedService<StaleSubmittedTimesheetReminderService>();
        services.AddHostedService<WebhookDeliveryBackgroundService>();
        return services;
    }

    public static WebApplication MapSystemEndpoints(this WebApplication app)
    {
        var version = typeof(InfrastructureSetup).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? typeof(InfrastructureSetup).Assembly.GetName().Version?.ToString() ?? "unknown";

        app.MapGet("/api/system/info", () => Results.Ok(new
        {
            name = "PeopleHub.Api",
            version,
            provider = "SqlServer",
            environment = app.Environment.EnvironmentName,
            startedAt = StartedAt,
            uptimeSeconds = (long)(DateTimeOffset.UtcNow - StartedAt).TotalSeconds,
        }))
        .WithTags("System")
        .WithName("SystemInfo");
        return app;
    }
}
