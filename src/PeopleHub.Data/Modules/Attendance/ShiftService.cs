using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Attendance;

/// <summary>
/// Tenant-defined shift patterns and per-employee assignments. Not yet consumed by
/// AttendanceService (which still has no concept of a shift when judging a check-in) - this is
/// the data model and CRUD for that future integration, not a behavior change to existing
/// attendance records.
/// </summary>
public interface IShiftService
{
    Task<IReadOnlyList<ShiftPatternDto>> ListPatternsAsync(CancellationToken ct = default);
    Task<ShiftPatternDto> CreatePatternAsync(ShiftPatternInput input, CancellationToken ct = default);
    Task<ShiftPatternDto> UpdatePatternAsync(Guid id, ShiftPatternInput input, CancellationToken ct = default);
    Task DeletePatternAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<ShiftAssignmentDto>> ListAssignmentsAsync(Guid employeeId, CancellationToken ct = default);
    Task<ShiftAssignmentDto> AssignAsync(ShiftAssignmentInput input, CancellationToken ct = default);

    /// <summary>The assignment covering <paramref name="date"/>, or null if the employee has none.</summary>
    Task<ShiftAssignmentDto?> GetActiveAssignmentAsync(Guid employeeId, DateOnly date, CancellationToken ct = default);
}

public sealed class ShiftService : IShiftService
{
    private readonly PeopleHubDbContext _db;

    public ShiftService(PeopleHubDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<IReadOnlyList<ShiftPatternDto>> ListPatternsAsync(CancellationToken ct = default)
    {
        List<ShiftPattern> rows = await _db.ShiftPatterns.AsNoTracking().OrderBy(p => p.Name).ToListAsync(ct);
        return rows.Select(ToDto).ToList();
    }

    public async Task<ShiftPatternDto> CreatePatternAsync(ShiftPatternInput input, CancellationToken ct = default)
    {
        ValidatePattern(input);
        var pattern = new ShiftPattern
        {
            Name = input.Name.Trim(), StartTime = input.StartTime, EndTime = input.EndTime, GraceMinutes = input.GraceMinutes,
        };
        _db.ShiftPatterns.Add(pattern);
        await SavePatternAsync(input.Name, ct);
        return ToDto(pattern);
    }

    public async Task<ShiftPatternDto> UpdatePatternAsync(Guid id, ShiftPatternInput input, CancellationToken ct = default)
    {
        ValidatePattern(input);
        ShiftPattern pattern = await _db.ShiftPatterns.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(ShiftPattern), id);
        pattern.Name = input.Name.Trim();
        pattern.StartTime = input.StartTime;
        pattern.EndTime = input.EndTime;
        pattern.GraceMinutes = input.GraceMinutes;
        await SavePatternAsync(input.Name, ct);
        return ToDto(pattern);
    }

    public async Task DeletePatternAsync(Guid id, CancellationToken ct = default)
    {
        ShiftPattern pattern = await _db.ShiftPatterns.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(ShiftPattern), id);
        _db.ShiftPatterns.Remove(pattern);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ShiftAssignmentDto>> ListAssignmentsAsync(Guid employeeId, CancellationToken ct = default)
    {
        List<EmployeeShiftAssignment> rows = await _db.EmployeeShiftAssignments.AsNoTracking()
            .Where(a => a.EmployeeId == employeeId)
            .OrderByDescending(a => a.EffectiveFrom)
            .ToListAsync(ct);
        return rows.Select(ToDto).ToList();
    }

    public async Task<ShiftAssignmentDto> AssignAsync(ShiftAssignmentInput input, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.EffectiveTo is DateOnly end && end < input.EffectiveFrom)
        {
            throw new PeopleHubDomainException("effectiveTo must not be before effectiveFrom.");
        }
        if (!await _db.Employees.AnyAsync(e => e.Id == input.EmployeeId, ct))
        {
            throw new EntityNotFoundException(nameof(Employee), input.EmployeeId);
        }
        if (!await _db.ShiftPatterns.AnyAsync(p => p.Id == input.ShiftPatternId, ct))
        {
            throw new EntityNotFoundException(nameof(ShiftPattern), input.ShiftPatternId);
        }

        var assignment = new EmployeeShiftAssignment
        {
            EmployeeId = input.EmployeeId,
            ShiftPatternId = input.ShiftPatternId,
            EffectiveFrom = input.EffectiveFrom,
            EffectiveTo = input.EffectiveTo,
        };
        _db.EmployeeShiftAssignments.Add(assignment);
        await _db.SaveChangesAsync(ct);
        return ToDto(assignment);
    }

    public async Task<ShiftAssignmentDto?> GetActiveAssignmentAsync(Guid employeeId, DateOnly date, CancellationToken ct = default)
    {
        EmployeeShiftAssignment? assignment = await _db.EmployeeShiftAssignments.AsNoTracking()
            .Where(a => a.EmployeeId == employeeId && a.EffectiveFrom <= date && (a.EffectiveTo == null || a.EffectiveTo >= date))
            .OrderByDescending(a => a.EffectiveFrom)
            .FirstOrDefaultAsync(ct);
        return assignment is null ? null : ToDto(assignment);
    }

    private async Task SavePatternAsync(string name, CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrorClassifier.IsUniqueViolation(ex))
        {
            throw new DuplicateShiftPatternNameException(name);
        }
    }

    private static void ValidatePattern(ShiftPatternInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 100)
        {
            throw new PeopleHubDomainException("Shift pattern name is required and may be at most 100 characters.");
        }
        if (input.GraceMinutes < 0)
        {
            throw new PeopleHubDomainException("graceMinutes must be zero or greater.");
        }
    }

    private static ShiftPatternDto ToDto(ShiftPattern p) => new(p.Id, p.Name, p.StartTime, p.EndTime, p.GraceMinutes);

    private static ShiftAssignmentDto ToDto(EmployeeShiftAssignment a) =>
        new(a.Id, a.EmployeeId, a.ShiftPatternId, a.EffectiveFrom, a.EffectiveTo);
}
