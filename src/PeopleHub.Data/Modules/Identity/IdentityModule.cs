using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Modules.Identity;

public static class IdentityModule
{
    /// <summary>Registers tenant/user management and the password hasher backing real login.</summary>
    public static IServiceCollection AddIdentityModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<IPasswordHasher<UserAccount>, PasswordHasher<UserAccount>>();
        services.AddScoped<IIdentityService, IdentityService>();
        services.AddMemoryCache();
        services.AddScoped<IPermissionResolver, PermissionResolver>();
        return services;
    }
}
