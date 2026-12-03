namespace PeopleHub.Data.Entities;

/// <summary>
/// A customer organization. The root of multi-tenancy: every Entity.TenantId points here. Not
/// itself tenant-scoped (see GlobalEntity).
/// </summary>
public class Tenant : GlobalEntity
{
    public string Name { get; set; } = string.Empty;

    /// <summary>URL/header-friendly identifier, unique across all tenants, used to resolve the
    /// tenant before a user is authenticated (login, signup).</summary>
    public string Slug { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
}

/// <summary>
/// A permission code (e.g. "leave.approve"). Global catalog: the same codes exist for every
/// tenant, so this is not tenant-scoped. Granted to roles via RolePermission.
/// </summary>
public class Permission : GlobalEntity
{
    public string Code { get; set; } = string.Empty;

    public string? Description { get; set; }
}

/// <summary>A named role within one tenant (e.g. Admin, HR, Manager, Employee). Every tenant gets
/// its own copies of the four built-in roles, seeded when the tenant is created.</summary>
public class Role : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
}

/// <summary>Grants a permission to a role. Both Role and Permission belong to/are visible from the
/// same tenant as this row (RolePermission.TenantId matches RolePermission.RoleId's tenant).</summary>
public class RolePermission : Entity
{
    public Guid RoleId { get; set; }

    public Guid PermissionId { get; set; }
}

/// <summary>A login within one tenant. Optionally linked to an Employee record (self-service); HR/
/// admin accounts need not be. Replaces the old config-only DevUsers store.</summary>
public class UserAccount : AuditableEntity
{
    public string Email { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public Guid RoleId { get; set; }

    public Guid? EmployeeId { get; set; }

    public bool IsActive { get; set; } = true;
}
