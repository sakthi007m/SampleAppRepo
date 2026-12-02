using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Performance;

/// <summary>How an actor relates to the employee whose data is requested.</summary>
internal readonly record struct PerformanceRelation(bool IsSelf, bool IsManager, bool IsPrivileged)
{
    public bool CanView => IsSelf || IsManager || IsPrivileged;

    /// <summary>Acting as the employee's manager (or HR/Admin) rather than as the employee.</summary>
    public bool CanManage => !IsSelf && (IsManager || IsPrivileged);
}

internal static class PerformanceAccess
{
    /// <summary>Requires the actor to be an Active employee and the subject to exist; returns their relation.</summary>
    public static async Task<PerformanceRelation> ResolveAsync(
        PeopleHubDbContext db, PerformanceActor actor, Guid subjectEmployeeId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(actor);
        await EmployeeGuard.EnsureActiveAsync(db, actor.EmployeeId, ct);

        Guid? managerId = await db.Employees.AsNoTracking()
            .Where(e => e.Id == subjectEmployeeId)
            .Select(e => e.ManagerId)
            .FirstOrDefaultAsync(ct);
        if (managerId is null && !await db.Employees.AnyAsync(e => e.Id == subjectEmployeeId, ct))
        {
            throw new EntityNotFoundException(nameof(Employee), subjectEmployeeId);
        }

        return new PerformanceRelation(
            IsSelf: actor.EmployeeId == subjectEmployeeId,
            IsManager: managerId == actor.EmployeeId,
            IsPrivileged: actor.IsPrivileged);
    }

    /// <summary>Employees visible as "team" to the actor: direct reports, or everyone for HR/Admin.</summary>
    public static IQueryable<Guid> TeamMemberIds(PeopleHubDbContext db, PerformanceActor actor)
    {
        IQueryable<Employee> employees = db.Employees.AsNoTracking();
        if (!actor.IsPrivileged)
        {
            employees = employees.Where(e => e.ManagerId == actor.EmployeeId);
        }
        return employees.Select(e => e.Id);
    }
}
