using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Identity;

public interface IIdentityService
{
    /// <summary>Creates a new tenant: the Tenant row, its four default roles (seeding the global
    /// Permission catalog the first time), and its first Admin user. Runs before any request is
    /// scoped to the new tenant, so every row sets TenantId explicitly rather than relying on the
    /// ambient stamp.</summary>
    Task<CreateTenantResult> CreateTenantAsync(CreateTenantRequest request, CancellationToken ct = default);

    /// <summary>Creates a user within an existing tenant. Callers must already have verified the
    /// caller is authorized for <paramref name="tenantId"/> (e.g. AdminOnly within that tenant).</summary>
    Task<UserAccountSummary> CreateUserAsync(Guid tenantId, CreateUserRequest request, CancellationToken ct = default);

    /// <summary>Looks up the user by tenant slug + email and verifies the password. Returns null on
    /// any mismatch (unknown tenant, unknown email, wrong password, inactive account) - callers
    /// must not distinguish these cases in the response, to avoid leaking which part was wrong.</summary>
    Task<AuthenticatedUser?> ValidateCredentialsAsync(string tenantSlug, string email, string password, CancellationToken ct = default);

    /// <summary>Lists every role in the tenant with the permission codes currently granted to it.</summary>
    Task<IReadOnlyList<RoleSummary>> ListRolesAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>Creates a custom role (IsSystemRole is always false for these) with the given permission grants.</summary>
    Task<RoleSummary> CreateRoleAsync(Guid tenantId, CreateRoleRequest request, CancellationToken ct = default);

    /// <summary>Renames (system roles reject a name change) and/or replaces a role's permission grants.
    /// Refuses to leave the tenant with no role holding admin.roles.</summary>
    Task<RoleSummary> UpdateRoleAsync(Guid tenantId, Guid roleId, UpdateRoleRequest request, CancellationToken ct = default);

    /// <summary>Deletes a custom role. Refuses system roles and roles still assigned to a user.</summary>
    Task DeleteRoleAsync(Guid tenantId, Guid roleId, CancellationToken ct = default);

    /// <summary>Reassigns a user's role within the same tenant.</summary>
    Task<UserAccountSummary> UpdateUserRoleAsync(Guid tenantId, Guid userId, Guid roleId, CancellationToken ct = default);
}

public sealed class IdentityService : IIdentityService
{
    private readonly PeopleHubDbContext _db;
    private readonly IPasswordHasher<UserAccount> _passwordHasher;

    public IdentityService(PeopleHubDbContext db, IPasswordHasher<UserAccount> passwordHasher)
    {
        _db = db;
        _passwordHasher = passwordHasher;
    }

    public async Task<CreateTenantResult> CreateTenantAsync(CreateTenantRequest request, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.TenantName);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.TenantSlug);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.AdminEmail);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.AdminPassword);

        string slug = request.TenantSlug.Trim().ToLowerInvariant();
        string adminEmail = request.AdminEmail.Trim().ToLowerInvariant();

        // Tenant is a GlobalEntity (not filtered), so this check always sees every tenant.
        bool slugTaken = await _db.Tenants.AnyAsync(t => t.Slug == slug, ct);
        if (slugTaken)
        {
            throw new DuplicateTenantSlugException(slug);
        }

        var tenant = new Tenant { Name = request.TenantName.Trim(), Slug = slug, IsActive = true };
        _db.Tenants.Add(tenant);

        await EnsurePermissionCatalogSeededAsync(ct);

        var roles = DefaultRoles.All
            .Select(name => new Role { TenantId = tenant.Id, Name = name })
            .ToDictionary(r => r.Name, r => r);
        _db.Roles.AddRange(roles.Values);

        foreach (var (roleName, permissionCodes) in DefaultRolePermissions.Map)
        {
            var permissionIds = await _db.Permissions
                .Where(p => permissionCodes.Contains(p.Code))
                .Select(p => p.Id)
                .ToListAsync(ct);
            foreach (var permissionId in permissionIds)
            {
                _db.RolePermissions.Add(new RolePermission
                {
                    TenantId = tenant.Id,
                    RoleId = roles[roleName].Id,
                    PermissionId = permissionId,
                });
            }
        }

        var admin = new UserAccount
        {
            TenantId = tenant.Id,
            Email = adminEmail,
            PasswordHash = string.Empty,
            RoleId = roles[DefaultRoles.Admin].Id,
            IsActive = true,
        };
        admin.PasswordHash = _passwordHasher.HashPassword(admin, request.AdminPassword);
        _db.UserAccounts.Add(admin);

        await _db.SaveChangesAsync(ct);
        return new CreateTenantResult(tenant.Id, tenant.Slug, admin.Id);
    }

    public async Task<UserAccountSummary> CreateUserAsync(Guid tenantId, CreateUserRequest request, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Email);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Password);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.RoleName);

        string email = request.Email.Trim().ToLowerInvariant();

        var role = await _db.Roles.IgnoreQueryFilters()
            .SingleOrDefaultAsync(r => r.TenantId == tenantId && r.Name == request.RoleName, ct)
            ?? throw new EntityNotFoundException("Role", request.RoleName);

        bool emailTaken = await _db.UserAccounts.IgnoreQueryFilters()
            .AnyAsync(u => u.TenantId == tenantId && u.Email == email, ct);
        if (emailTaken)
        {
            throw new DuplicateUserEmailException(email);
        }

        var user = new UserAccount
        {
            TenantId = tenantId,
            Email = email,
            PasswordHash = string.Empty,
            RoleId = role.Id,
            EmployeeId = request.EmployeeId,
            IsActive = true,
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);
        _db.UserAccounts.Add(user);
        await _db.SaveChangesAsync(ct);

        return new UserAccountSummary(user.Id, user.Email, role.Name, user.EmployeeId, user.IsActive);
    }

    public async Task<AuthenticatedUser?> ValidateCredentialsAsync(
        string tenantSlug, string email, string password, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(tenantSlug) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return null;
        }

        string slug = tenantSlug.Trim().ToLowerInvariant();
        string normalizedEmail = email.Trim().ToLowerInvariant();

        // A login request has no ambient tenant yet, so every lookup here must bypass the
        // tenant query filter explicitly rather than relying on ICurrentTenantService.
        var tenant = await _db.Tenants.SingleOrDefaultAsync(t => t.Slug == slug && t.IsActive, ct);
        if (tenant is null)
        {
            return null;
        }

        var user = await _db.UserAccounts.IgnoreQueryFilters()
            .SingleOrDefaultAsync(u => u.TenantId == tenant.Id && u.Email == normalizedEmail && u.IsActive, ct);
        if (user is null)
        {
            return null;
        }

        var verification = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (verification == PasswordVerificationResult.Failed)
        {
            return null;
        }

        var role = await _db.Roles.IgnoreQueryFilters().SingleAsync(r => r.Id == user.RoleId, ct);
        return new AuthenticatedUser(tenant.Id, user.Id, role.Id, user.Email, role.Name, user.EmployeeId);
    }

    public async Task<IReadOnlyList<RoleSummary>> ListRolesAsync(Guid tenantId, CancellationToken ct = default)
    {
        var roles = await _db.Roles.Where(r => r.TenantId == tenantId).ToListAsync(ct);
        var grants = await _db.RolePermissions
            .Where(rp => rp.TenantId == tenantId)
            .Join(_db.Permissions, rp => rp.PermissionId, p => p.Id, (rp, p) => new { rp.RoleId, p.Code })
            .ToListAsync(ct);

        return roles
            .Select(r => new RoleSummary(
                r.Id,
                r.Name,
                DefaultRoles.All.Contains(r.Name),
                grants.Where(g => g.RoleId == r.Id).Select(g => g.Code).ToArray()))
            .ToArray();
    }

    public async Task<RoleSummary> CreateRoleAsync(Guid tenantId, CreateRoleRequest request, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Name);
        string name = request.Name.Trim();

        bool nameTaken = await _db.Roles.AnyAsync(r => r.TenantId == tenantId && r.Name == name, ct);
        if (nameTaken)
        {
            throw new RoleInUseException($"A role named '{name}' already exists in this tenant.");
        }

        var role = new Role { TenantId = tenantId, Name = name };
        _db.Roles.Add(role);
        await GrantPermissionsAsync(tenantId, role.Id, request.PermissionCodes, ct);
        await _db.SaveChangesAsync(ct);

        return new RoleSummary(role.Id, role.Name, false, request.PermissionCodes);
    }

    public async Task<RoleSummary> UpdateRoleAsync(Guid tenantId, Guid roleId, UpdateRoleRequest request, CancellationToken ct = default)
    {
        var role = await _db.Roles.SingleOrDefaultAsync(r => r.TenantId == tenantId && r.Id == roleId, ct)
            ?? throw new EntityNotFoundException("Role", roleId);
        bool isSystemRole = DefaultRoles.All.Contains(role.Name);

        if (!string.IsNullOrWhiteSpace(request.Name) && request.Name.Trim() != role.Name)
        {
            if (isSystemRole)
            {
                throw new SystemRoleImmutableException(role.Name);
            }
            role.Name = request.Name.Trim();
        }

        if (!request.PermissionCodes.Contains(PermissionCatalog.AdminRoles))
        {
            bool anyOtherRoleHasAdminRoles = await _db.RolePermissions
                .Where(rp => rp.TenantId == tenantId && rp.RoleId != roleId)
                .Join(_db.Permissions, rp => rp.PermissionId, p => p.Id, (rp, p) => p.Code)
                .AnyAsync(code => code == PermissionCatalog.AdminRoles, ct);
            bool thisRoleHasItToday = await _db.RolePermissions
                .Where(rp => rp.TenantId == tenantId && rp.RoleId == roleId)
                .Join(_db.Permissions, rp => rp.PermissionId, p => p.Id, (rp, p) => p.Code)
                .AnyAsync(code => code == PermissionCatalog.AdminRoles, ct);
            if (thisRoleHasItToday && !anyOtherRoleHasAdminRoles)
            {
                throw new RoleInUseException(
                    "Removing 'Create custom roles and manage permission grants' from this role would leave the tenant with no way to manage roles.");
            }
        }

        var existingGrants = await _db.RolePermissions.Where(rp => rp.TenantId == tenantId && rp.RoleId == roleId).ToListAsync(ct);
        _db.RolePermissions.RemoveRange(existingGrants);
        await GrantPermissionsAsync(tenantId, roleId, request.PermissionCodes, ct);
        await _db.SaveChangesAsync(ct);

        return new RoleSummary(role.Id, role.Name, isSystemRole, request.PermissionCodes);
    }

    public async Task DeleteRoleAsync(Guid tenantId, Guid roleId, CancellationToken ct = default)
    {
        var role = await _db.Roles.SingleOrDefaultAsync(r => r.TenantId == tenantId && r.Id == roleId, ct)
            ?? throw new EntityNotFoundException("Role", roleId);
        if (DefaultRoles.All.Contains(role.Name))
        {
            throw new SystemRoleImmutableException(role.Name);
        }

        bool inUse = await _db.UserAccounts.AnyAsync(u => u.TenantId == tenantId && u.RoleId == roleId, ct);
        if (inUse)
        {
            throw new RoleInUseException($"Role '{role.Name}' still has users assigned to it.");
        }

        var grants = await _db.RolePermissions.Where(rp => rp.TenantId == tenantId && rp.RoleId == roleId).ToListAsync(ct);
        _db.RolePermissions.RemoveRange(grants);
        _db.Roles.Remove(role);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<UserAccountSummary> UpdateUserRoleAsync(Guid tenantId, Guid userId, Guid roleId, CancellationToken ct = default)
    {
        var user = await _db.UserAccounts.SingleOrDefaultAsync(u => u.TenantId == tenantId && u.Id == userId, ct)
            ?? throw new EntityNotFoundException("User", userId);
        var role = await _db.Roles.SingleOrDefaultAsync(r => r.TenantId == tenantId && r.Id == roleId, ct)
            ?? throw new EntityNotFoundException("Role", roleId);

        user.RoleId = role.Id;
        await _db.SaveChangesAsync(ct);

        return new UserAccountSummary(user.Id, user.Email, role.Name, user.EmployeeId, user.IsActive);
    }

    private async Task GrantPermissionsAsync(Guid tenantId, Guid roleId, IReadOnlyList<string> permissionCodes, CancellationToken ct)
    {
        if (permissionCodes.Count == 0)
        {
            return;
        }
        var permissionIds = await _db.Permissions.Where(p => permissionCodes.Contains(p.Code)).Select(p => p.Id).ToListAsync(ct);
        foreach (var permissionId in permissionIds)
        {
            _db.RolePermissions.Add(new RolePermission { TenantId = tenantId, RoleId = roleId, PermissionId = permissionId });
        }
    }

    /// <summary>Seeds any PermissionCatalog codes the Permissions table is missing (first run ever,
    /// or a catalog entry added after tenants already existed), then grants newly-added codes to
    /// each tenant's own system roles per DefaultRolePermissions.Map so existing tenants don't need
    /// a migration to pick up a new permission.</summary>
    private async Task EnsurePermissionCatalogSeededAsync(CancellationToken ct)
    {
        var existingCodes = await _db.Permissions.Select(p => p.Code).ToListAsync(ct);
        var missing = PermissionCatalog.All.Where(p => !existingCodes.Contains(p.Code)).ToList();
        if (missing.Count == 0)
        {
            return;
        }

        _db.Permissions.AddRange(missing.Select(p => new Permission { Code = p.Code, Description = p.Description }));
        await _db.SaveChangesAsync(ct);

        if (existingCodes.Count == 0)
        {
            return; // brand-new install: CreateTenantAsync's own seeding grants everything for the first tenant.
        }

        var missingCodes = missing.Select(p => p.Code).ToHashSet();
        var newPermissionIds = await _db.Permissions
            .Where(p => missingCodes.Contains(p.Code))
            .ToDictionaryAsync(p => p.Code, p => p.Id, ct);

        var systemRoles = await _db.Roles.IgnoreQueryFilters()
            .Where(r => DefaultRoles.All.Contains(r.Name))
            .ToListAsync(ct);
        foreach (var role in systemRoles)
        {
            if (!DefaultRolePermissions.Map.TryGetValue(role.Name, out var grantedCodes))
            {
                continue;
            }
            foreach (var code in grantedCodes.Where(missingCodes.Contains))
            {
                _db.RolePermissions.Add(new RolePermission
                {
                    TenantId = role.TenantId,
                    RoleId = role.Id,
                    PermissionId = newPermissionIds[code],
                });
            }
        }
    }
}
