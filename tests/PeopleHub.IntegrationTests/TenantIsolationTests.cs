using System.Net;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PeopleHub.Data;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Identity;
using Xunit;

namespace PeopleHub.IntegrationTests;

/// <summary>
/// The highest-priority test in the multi-tenant foundation: a cross-tenant data leak is the one
/// bug that can't ship. Proves the global query filter (PeopleHubDbContext.ApplyTenantQueryFilters)
/// actually isolates two tenants, and that per-tenant unique indexes (e.g. employee code/email) do
/// not collide across tenants.
/// </summary>
public sealed class TenantIsolationTests : DatabaseTestBase
{
    public TenantIsolationTests(DatabaseFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public async Task Employees_AreScopedToTheirOwnTenant()
    {
        Guid tenantA = Guid.NewGuid();
        Guid tenantB = Guid.NewGuid();

        await using (var db = Fixture.CreateContextForTenant(tenantA))
        {
            db.Departments.Add(new Department { Name = "Engineering" });
            db.Designations.Add(new Designation { Title = "Engineer", Level = 1 });
            await db.SaveChangesAsync();
        }
        await using (var db = Fixture.CreateContextForTenant(tenantB))
        {
            db.Departments.Add(new Department { Name = "Engineering" }); // same name, different tenant: must not collide
            db.Designations.Add(new Designation { Title = "Engineer", Level = 1 });
            await db.SaveChangesAsync();
        }

        Guid employeeAId;
        Guid employeeBId;
        await using (var dbA = Fixture.CreateContextForTenant(tenantA))
        {
            var dept = await dbA.Departments.SingleAsync();
            var designation = await dbA.Designations.SingleAsync();
            var employee = new Employee
            {
                Code = "SHARED", // same code as tenant B's employee below: must not collide
                FirstName = "Ada", LastName = "Lovelace", Email = "shared@example.test",
                HireDate = new DateOnly(2024, 1, 1), DepartmentId = dept.Id, DesignationId = designation.Id,
            };
            dbA.Employees.Add(employee);
            await dbA.SaveChangesAsync();
            employeeAId = employee.Id;
        }
        await using (var dbB = Fixture.CreateContextForTenant(tenantB))
        {
            var dept = await dbB.Departments.SingleAsync();
            var designation = await dbB.Designations.SingleAsync();
            var employee = new Employee
            {
                Code = "SHARED", Email = "shared@example.test", // same code/email as tenant A's: must not collide
                FirstName = "Grace", LastName = "Hopper",
                HireDate = new DateOnly(2024, 1, 1), DepartmentId = dept.Id, DesignationId = designation.Id,
            };
            dbB.Employees.Add(employee);
            await dbB.SaveChangesAsync();
            employeeBId = employee.Id;
        }

        await using (var dbA = Fixture.CreateContextForTenant(tenantA))
        {
            var employees = await dbA.Employees.ToListAsync();
            employees.Should().ContainSingle(e => e.Id == employeeAId);
            employees.Should().NotContain(e => e.Id == employeeBId, "tenant A must never see tenant B's employee");
        }
        await using (var dbB = Fixture.CreateContextForTenant(tenantB))
        {
            var employees = await dbB.Employees.ToListAsync();
            employees.Should().ContainSingle(e => e.Id == employeeBId);
            employees.Should().NotContain(e => e.Id == employeeAId, "tenant B must never see tenant A's employee");
        }

        // A context with no tenant resolved (the "no tenant" bucket every raw-constructed/test
        // context without an explicit tenant uses) must see neither real tenant's data either.
        await using (var dbNone = Fixture.CreateContext())
        {
            var employees = await dbNone.Employees.ToListAsync();
            employees.Should().NotContain(e => e.Id == employeeAId || e.Id == employeeBId);
        }
    }

    [Fact]
    public async Task CreateTenantAsync_SeedsRolesAndAdmin_AndLoginIsolatesByTenant()
    {
        var services = new ServiceCollection();
        services.AddPeopleHubData(Fixture.ConnectionString);
        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var identity = scope.ServiceProvider.GetRequiredService<IIdentityService>();

        string slugA = "tenant-a-" + Guid.NewGuid().ToString("N")[..8];
        string slugB = "tenant-b-" + Guid.NewGuid().ToString("N")[..8];

        var tenantA = await identity.CreateTenantAsync(
            new CreateTenantRequest("Tenant A", slugA, "admin@example.test", "Str0ngPassw0rd!"));
        var tenantB = await identity.CreateTenantAsync(
            // Same admin email as tenant A: must not collide, since UserAccount is unique per (tenant, email).
            new CreateTenantRequest("Tenant B", slugB, "admin@example.test", "AnotherStr0ngPassw0rd!"));

        tenantA.TenantId.Should().NotBe(tenantB.TenantId);

        var loginA = await identity.ValidateCredentialsAsync(slugA, "admin@example.test", "Str0ngPassw0rd!");
        loginA.Should().NotBeNull();
        loginA!.TenantId.Should().Be(tenantA.TenantId);
        loginA.RoleName.Should().Be(DefaultRoles.Admin);

        // Tenant A's password must not authenticate tenant B's identically-named admin.
        var crossTenantAttempt = await identity.ValidateCredentialsAsync(slugB, "admin@example.test", "Str0ngPassw0rd!");
        crossTenantAttempt.Should().BeNull();

        var loginB = await identity.ValidateCredentialsAsync(slugB, "admin@example.test", "AnotherStr0ngPassw0rd!");
        loginB.Should().NotBeNull();
        loginB!.TenantId.Should().Be(tenantB.TenantId);

        var wrongPassword = await identity.ValidateCredentialsAsync(slugA, "admin@example.test", "wrong");
        wrongPassword.Should().BeNull();

        var unknownTenant = await identity.ValidateCredentialsAsync("no-such-tenant", "admin@example.test", "Str0ngPassw0rd!");
        unknownTenant.Should().BeNull();
    }
}

/// <summary>HTTP-level smoke test for the tenant signup endpoint (works regardless of Auth:Enabled,
/// since it is explicitly anonymous). Login itself with Auth enabled needs its own host and isn't
/// covered here - see docs/testing.md "Not covered".</summary>
public sealed class TenantEndpointTests : ApiTestBase
{
    public TenantEndpointTests(DatabaseFixture fixture) : base(fixture)
    {
    }

    private sealed record CreateTenantResponse(Guid TenantId, string TenantSlug, Guid AdminUserId);

    [Fact]
    public async Task CreateTenant_Then_DuplicateSlug_Conflicts()
    {
        string slug = "http-tenant-" + Guid.NewGuid().ToString("N")[..8];
        var payload = new
        {
            tenantName = "HTTP Tenant",
            tenantSlug = slug,
            adminEmail = $"admin-{Guid.NewGuid():N}@example.test",
            adminPassword = "Str0ngPassw0rd!",
        };

        var created = await PostAsync<CreateTenantResponse>("/api/tenants", payload, HttpStatusCode.Created);
        created.TenantSlug.Should().Be(slug);

        var conflict = await Client.PostAsync("/api/tenants", Body(payload with { adminEmail = $"other-{Guid.NewGuid():N}@example.test" }));
        await AssertProblemAsync(conflict, HttpStatusCode.Conflict);
    }
}
