using PeopleHub.Data.Providers;

namespace PeopleHub.IntegrationTests;

/// <summary>Test double for ICurrentTenantService that always resolves to one fixed tenant,
/// standing in for HttpCurrentTenantService (which needs a real HTTP request).</summary>
internal sealed class FixedCurrentTenantService : ICurrentTenantService
{
    public FixedCurrentTenantService(Guid tenantId) => TenantId = tenantId;

    public Guid? TenantId { get; }
}
