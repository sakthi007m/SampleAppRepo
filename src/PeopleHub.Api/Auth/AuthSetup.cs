using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using PeopleHub.Data.Modules.Identity;
using PeopleHub.Data.Providers;

namespace PeopleHub.Api.Auth;

public sealed record LoginRequest(
    [property: Required] string? TenantSlug,
    [property: Required] string? Email,
    [property: Required] string? Password);

public sealed record LoginResponse(string AccessToken, string TokenType, DateTimeOffset ExpiresAt, string Role, Guid TenantId);

public static class AuthSetup
{
    private const int MinimumKeyLength = 32;

    /// <summary>Registers JWT bearer auth and the role policies. Returns the resolved options.</summary>
    public static AuthOptions AddPeopleHubAuth(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var options = new AuthOptions();
        configuration.GetSection("Auth").Bind(options);

        if (options.Enabled)
        {
            options.JwtKey = ResolveKey(options.JwtKey, environment);
        }
        services.AddSingleton(options);
        services.AddHttpContextAccessor();
        services.Replace(ServiceDescriptor.Singleton<PeopleHub.Data.Interceptors.ICurrentActor, HttpCurrentActor>());
        services.Replace(ServiceDescriptor.Singleton<ICurrentTenantService, HttpCurrentTenantService>());
        // Scoped, not Singleton: it depends on IPermissionResolver, which holds a scoped DbContext.
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();

        var authentication = services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme);
        if (options.Enabled)
        {
            authentication.AddJwtBearer(bearer =>
            {
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = options.Issuer,
                    ValidAudience = options.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.JwtKey!)),
                    NameClaimType = JwtRegisteredClaimNames.Email,
                    RoleClaimType = ClaimTypes.Role,
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
            });
        }
        else
        {
            authentication.AddJwtBearer(); // scheme must exist; never challenged because policies pass
        }

        services.AddAuthorization(authorization =>
        {
            var permissionCodes = PermissionCatalog.All.Select(p => p.Code);

            if (!options.Enabled)
            {
                var passThroughNames = new[] { PeopleHubPolicies.Authenticated, PeopleHubPolicies.HrOrAdmin,
                                                PeopleHubPolicies.ManagerOrAbove, PeopleHubPolicies.AdminOnly }
                    .Concat(permissionCodes);
                foreach (var name in passThroughNames)
                {
                    authorization.AddPolicy(name, policy => policy.RequireAssertion(_ => true));
                }
                return;
            }

            authorization.AddPolicy(PeopleHubPolicies.Authenticated, p => p.RequireAuthenticatedUser());
            authorization.AddPolicy(PeopleHubPolicies.HrOrAdmin,
                p => p.RequireAuthenticatedUser().RequireRole(PeopleHubRoles.Admin, PeopleHubRoles.HR));
            authorization.AddPolicy(PeopleHubPolicies.ManagerOrAbove,
                p => p.RequireAuthenticatedUser().RequireRole(PeopleHubRoles.Admin, PeopleHubRoles.HR, PeopleHubRoles.Manager));
            authorization.AddPolicy(PeopleHubPolicies.AdminOnly,
                p => p.RequireAuthenticatedUser().RequireRole(PeopleHubRoles.Admin));
            foreach (var code in permissionCodes)
            {
                authorization.AddPolicy(code, p => p.RequireAuthenticatedUser().AddRequirements(new PermissionRequirement(code)));
            }
            authorization.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
        });

        return options;
    }

    public static void AddBearerToSwagger(this Swashbuckle.AspNetCore.SwaggerGen.SwaggerGenOptions swagger)
    {
        var scheme = new OpenApiSecurityScheme
        {
            Name = "Authorization",
            Description = "Paste the token returned by POST /api/auth/login.",
            In = ParameterLocation.Header,
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" },
        };
        swagger.AddSecurityDefinition("Bearer", scheme);
        swagger.AddSecurityRequirement(new OpenApiSecurityRequirement { [scheme] = Array.Empty<string>() });
    }

    public static WebApplication MapAuthEndpoints(this WebApplication app)
    {
        app.MapPost("/api/auth/login", async (
            LoginRequest request, AuthOptions options, IIdentityService identity, ILogger<LoginRequest> logger, CancellationToken ct) =>
        {
            if (!options.Enabled)
            {
                return Results.Problem(statusCode: 404, title: "Authentication is disabled",
                    detail: "Set Auth:Enabled=true to use login.");
            }
            if (string.IsNullOrWhiteSpace(request.TenantSlug)
                || string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
            {
                return Results.Problem(statusCode: 400, title: "Invalid login request",
                    detail: "tenantSlug, email and password are required.");
            }

            var user = await identity.ValidateCredentialsAsync(request.TenantSlug, request.Email, request.Password, ct);
            if (user is null)
            {
                logger.LogWarning("Failed login attempt");
                return Results.Problem(statusCode: 401, title: "Invalid credentials",
                    detail: "The tenant, email or password is incorrect.");
            }

            return Results.Ok(IssueToken(user, options));
        })
        .AllowAnonymous()
        .WithTags("Auth")
        .WithName("Login");
        return app;
    }

    private static LoginResponse IssueToken(AuthenticatedUser user, AuthOptions options)
    {
        var expires = DateTimeOffset.UtcNow.AddMinutes(options.TokenLifetimeMinutes);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.EmployeeId?.ToString() ?? user.UserId.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(ClaimTypes.Role, user.RoleName),
            new(PermissionAuthorizationHandler.RoleIdClaimType, user.RoleId.ToString()),
            new(HttpCurrentTenantService.TenantClaimType, user.TenantId.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
        };
        if (user.EmployeeId is not null)
        {
            claims.Add(new Claim("employee_id", user.EmployeeId.Value.ToString()));
        }

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.JwtKey!)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(options.Issuer, options.Audience, claims,
            notBefore: DateTime.UtcNow, expires: expires.UtcDateTime, signingCredentials: credentials);
        return new LoginResponse(
            new JwtSecurityTokenHandler().WriteToken(token), "Bearer", expires, user.RoleName, user.TenantId);
    }

    private static string ResolveKey(string? configured, IHostEnvironment environment)
    {
        if (!string.IsNullOrWhiteSpace(configured))
        {
            if (configured.Length < MinimumKeyLength)
            {
                throw new InvalidOperationException(
                    $"Auth:JwtKey must be at least {MinimumKeyLength} characters long.");
            }
            return configured;
        }
        if (!environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "Auth:Enabled is true but Auth:JwtKey is not configured. Set the Auth__JwtKey environment variable.");
        }
        // Development only: ephemeral key, tokens become invalid after restart.
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    }
}
