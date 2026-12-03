using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Services;

public sealed record LeavePolicyDto(
    Guid Id, Guid LeaveTypeId, Guid? DesignationId,
    decimal AccrualDaysPerYear, decimal MaxCarryForwardDays, decimal MaxBalanceDays);

public sealed record LeavePolicyInput(
    Guid LeaveTypeId, Guid? DesignationId,
    decimal AccrualDaysPerYear, decimal MaxCarryForwardDays, decimal MaxBalanceDays);

/// <summary>Another policy already exists for this (leave type, designation) pair (maps to 409).</summary>
public class DuplicateLeavePolicyException : InvalidStateTransitionException
{
    public DuplicateLeavePolicyException(Guid leaveTypeId, Guid? designationId)
        : base(designationId is null
            ? $"A default leave policy already exists for leave type '{leaveTypeId}'."
            : $"A leave policy already exists for leave type '{leaveTypeId}' and designation '{designationId}'.")
    {
    }
}

/// <summary>
/// Tenant-configurable accrual/carry-forward rules per leave type, optionally narrowed to a
/// designation. Not yet consumed by LeaveService's balance calculation (which still applies the
/// fixed weekday/holiday exclusion rule) - this is the data model for that future integration,
/// not a behavior change to existing leave requests.
/// </summary>
public interface ILeavePolicyService
{
    Task<IReadOnlyList<LeavePolicyDto>> ListAsync(Guid? leaveTypeId = null, CancellationToken ct = default);
    Task<LeavePolicyDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<LeavePolicyDto> CreateAsync(LeavePolicyInput input, CancellationToken ct = default);
    Task<LeavePolicyDto> UpdateAsync(Guid id, LeavePolicyInput input, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>The designation-specific policy if one exists, else the leave type's default
    /// (DesignationId == null) policy, else null if neither is configured.</summary>
    Task<LeavePolicyDto?> GetApplicablePolicyAsync(Guid leaveTypeId, Guid? designationId, CancellationToken ct = default);
}

public sealed class LeavePolicyService : ILeavePolicyService
{
    private readonly PeopleHubDbContext _db;

    public LeavePolicyService(PeopleHubDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<IReadOnlyList<LeavePolicyDto>> ListAsync(Guid? leaveTypeId = null, CancellationToken ct = default)
    {
        IQueryable<LeavePolicy> query = _db.LeavePolicies.AsNoTracking();
        if (leaveTypeId is Guid id)
        {
            query = query.Where(p => p.LeaveTypeId == id);
        }
        List<LeavePolicy> rows = await query.OrderBy(p => p.LeaveTypeId).ToListAsync(ct);
        return rows.Select(ToDto).ToList();
    }

    public async Task<LeavePolicyDto> GetAsync(Guid id, CancellationToken ct = default) =>
        ToDto(await _db.LeavePolicies.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(LeavePolicy), id));

    public async Task<LeavePolicyDto> CreateAsync(LeavePolicyInput input, CancellationToken ct = default)
    {
        await ValidateAsync(input, excludingId: null, ct);
        var policy = new LeavePolicy
        {
            LeaveTypeId = input.LeaveTypeId,
            DesignationId = input.DesignationId,
            AccrualDaysPerYear = input.AccrualDaysPerYear,
            MaxCarryForwardDays = input.MaxCarryForwardDays,
            MaxBalanceDays = input.MaxBalanceDays,
        };
        _db.LeavePolicies.Add(policy);
        await _db.SaveChangesAsync(ct);
        return ToDto(policy);
    }

    public async Task<LeavePolicyDto> UpdateAsync(Guid id, LeavePolicyInput input, CancellationToken ct = default)
    {
        LeavePolicy policy = await _db.LeavePolicies.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(LeavePolicy), id);
        await ValidateAsync(input, excludingId: id, ct);

        policy.LeaveTypeId = input.LeaveTypeId;
        policy.DesignationId = input.DesignationId;
        policy.AccrualDaysPerYear = input.AccrualDaysPerYear;
        policy.MaxCarryForwardDays = input.MaxCarryForwardDays;
        policy.MaxBalanceDays = input.MaxBalanceDays;
        await _db.SaveChangesAsync(ct);
        return ToDto(policy);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        LeavePolicy policy = await _db.LeavePolicies.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(LeavePolicy), id);
        _db.LeavePolicies.Remove(policy);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<LeavePolicyDto?> GetApplicablePolicyAsync(Guid leaveTypeId, Guid? designationId, CancellationToken ct = default)
    {
        if (designationId is Guid d)
        {
            LeavePolicy? specific = await _db.LeavePolicies.AsNoTracking()
                .FirstOrDefaultAsync(p => p.LeaveTypeId == leaveTypeId && p.DesignationId == d, ct);
            if (specific is not null)
            {
                return ToDto(specific);
            }
        }
        LeavePolicy? fallback = await _db.LeavePolicies.AsNoTracking()
            .FirstOrDefaultAsync(p => p.LeaveTypeId == leaveTypeId && p.DesignationId == null, ct);
        return fallback is null ? null : ToDto(fallback);
    }

    private async Task ValidateAsync(LeavePolicyInput input, Guid? excludingId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.AccrualDaysPerYear < 0 || input.MaxCarryForwardDays < 0 || input.MaxBalanceDays < 0)
        {
            throw new PeopleHubDomainException("Leave policy amounts must be zero or greater.");
        }
        await RequireExistsAsync(_db.LeaveTypes, input.LeaveTypeId, nameof(LeaveType), ct);
        if (input.DesignationId is Guid designationId)
        {
            await RequireExistsAsync(_db.Designations, designationId, nameof(Designation), ct);
        }

        bool duplicate = await _db.LeavePolicies.AnyAsync(p =>
            p.Id != (excludingId ?? Guid.Empty) &&
            p.LeaveTypeId == input.LeaveTypeId && p.DesignationId == input.DesignationId, ct);
        if (duplicate)
        {
            throw new DuplicateLeavePolicyException(input.LeaveTypeId, input.DesignationId);
        }
    }

    private static async Task RequireExistsAsync<T>(IQueryable<T> set, Guid id, string entityName, CancellationToken ct)
        where T : Entities.Entity
    {
        if (!await set.AnyAsync(e => e.Id == id, ct))
        {
            throw new EntityNotFoundException(entityName, id);
        }
    }

    private static LeavePolicyDto ToDto(LeavePolicy p) =>
        new(p.Id, p.LeaveTypeId, p.DesignationId, p.AccrualDaysPerYear, p.MaxCarryForwardDays, p.MaxBalanceDays);
}
