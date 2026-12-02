using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Services;

internal static class EmployeeGuard
{
    /// <summary>Throws EntityNotFoundException if the employee is missing, EmployeeNotActiveException if not Active.</summary>
    public static async Task EnsureActiveAsync(PeopleHubDbContext db, Guid employeeId, CancellationToken ct)
    {
        EmployeeStatus? status = await db.Employees
            .AsNoTracking()
            .Where(e => e.Id == employeeId)
            .Select(e => (EmployeeStatus?)e.Status)
            .FirstOrDefaultAsync(ct);

        if (status is null)
        {
            throw new EntityNotFoundException(nameof(Employee), employeeId);
        }
        if (status != EmployeeStatus.Active)
        {
            throw new EmployeeNotActiveException(employeeId, status.Value.ToString());
        }
    }
}
