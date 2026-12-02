using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace PeopleHub.Data.Providers;

/// <summary>Keeps one cached EF model per provider because OnModelCreating is provider-aware.</summary>
internal sealed class ProviderModelCacheKeyFactory : IModelCacheKeyFactory
{
    public object Create(DbContext context, bool designTime)
        => (context.GetType(), context.Database.ProviderName, designTime);
}
