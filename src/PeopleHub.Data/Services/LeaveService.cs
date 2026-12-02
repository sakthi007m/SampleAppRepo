using System.Data;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Services;

public interface ILeaveService
{
    /// <summary>Approves a Pending request and deducts its days from the balance of the request's start year.</summary>
    Task<LeaveRequest> ApproveAsync(Guid leaveRequestId, Guid approverId, CancellationToken cancellationToken = default);

    /// <summary>Cancels a Pending or Approved request; an Approved request has its days restored to the balance.</summary>
    Task<LeaveRequest> CancelAsync(Guid leaveRequestId, CancellationToken cancellationToken = default);

    /// <summary>As above, and records who cancelled (must be an Active employee) and when.</summary>
    Task<LeaveRequest> CancelAsync(Guid leaveRequestId, Guid cancelledById, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a Pending request. Days is the number of Mon-Fri non-holiday days in the range; every year the range touches
    /// must have a balance covering its share.
    /// </summary>
    Task<LeaveRequest> RequestAsync(Guid employeeId, Guid leaveTypeId, DateOnly startDate, DateOnly endDate,
        string? reason, CancellationToken cancellationToken = default);

    /// <summary>Rejects a Pending request.</summary>
    Task<LeaveRequest> RejectAsync(Guid leaveRequestId, Guid approverId, CancellationToken cancellationToken = default);

    Task<PagedResult<LeaveRequest>> ListRequestsAsync(Guid? employeeId, LeaveRequestStatus? status,
        int page = 1, int pageSize = 50, CancellationToken cancellationToken = default);

    Task<LeaveRequest> GetRequestAsync(Guid leaveRequestId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LeaveBalance>> GetBalancesAsync(Guid employeeId, int? year = null, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LeaveType>> ListLeaveTypesAsync(CancellationToken cancellationToken = default);
}

public sealed class LeaveService : ILeaveService
{
    private readonly PeopleHubDbContext _db;

    public LeaveService(PeopleHubDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public Task<LeaveRequest> ApproveAsync(Guid leaveRequestId, Guid approverId, CancellationToken cancellationToken = default)
    {
        return TransactionRunner.ExecuteAsync(_db, nameof(ApproveAsync), IsolationLevel.ReadCommitted, async ct =>
        {
            LeaveRequest request = await LoadRequestAsync(leaveRequestId, ct);
            if (request.Status != LeaveRequestStatus.Pending)
            {
                throw new InvalidStateTransitionException(
                    $"Leave request '{leaveRequestId}' is {request.Status}; only Pending requests can be approved.");
            }

            await EmployeeGuard.EnsureActiveAsync(_db, request.EmployeeId, ct);
            await EmployeeGuard.EnsureActiveAsync(_db, approverId, ct);

            foreach ((LeaveBalance balance, decimal days) in await LoadAllocatedBalancesAsync(request, ct))
            {
                if (balance.Balance < days)
                {
                    throw new InsufficientLeaveBalanceException(leaveRequestId, balance.Balance, days);
                }

                balance.Balance -= days;
                balance.Used += days;
            }
            request.Status = LeaveRequestStatus.Approved;
            request.ReviewedById = approverId;
            request.ReviewedAt = DateTimeOffset.UtcNow;

            await _db.SaveChangesAsync(ct);
            return request;
        }, cancellationToken);
    }

    public Task<LeaveRequest> CancelAsync(Guid leaveRequestId, CancellationToken cancellationToken = default)
        => CancelCoreAsync(leaveRequestId, null, cancellationToken);

    public Task<LeaveRequest> CancelAsync(Guid leaveRequestId, Guid cancelledById, CancellationToken cancellationToken = default)
        => CancelCoreAsync(leaveRequestId, cancelledById, cancellationToken);

    private Task<LeaveRequest> CancelCoreAsync(Guid leaveRequestId, Guid? cancelledById, CancellationToken cancellationToken)
    {
        return TransactionRunner.ExecuteAsync(_db, nameof(CancelAsync), IsolationLevel.ReadCommitted, async ct =>
        {
            LeaveRequest request = await LoadRequestAsync(leaveRequestId, ct);
            if (cancelledById.HasValue)
            {
                await EmployeeGuard.EnsureActiveAsync(_db, cancelledById.Value, ct);
            }
            if (request.Status != LeaveRequestStatus.Pending && request.Status != LeaveRequestStatus.Approved)
            {
                throw new InvalidStateTransitionException(
                    $"Leave request '{leaveRequestId}' is {request.Status}; only Pending or Approved requests can be cancelled.");
            }

            if (request.Status == LeaveRequestStatus.Approved)
            {
                foreach ((LeaveBalance balance, decimal days) in await LoadAllocatedBalancesAsync(request, ct))
                {
                    balance.Balance += days;
                    balance.Used -= days;
                }
            }

            request.Status = LeaveRequestStatus.Cancelled;
            request.CancelledById = cancelledById;
            request.CancelledAt = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(ct);
            return request;
        }, cancellationToken);
    }

    private async Task<LeaveRequest> LoadRequestAsync(Guid leaveRequestId, CancellationToken ct)
    {
        LeaveRequest? request = await _db.LeaveRequests.FirstOrDefaultAsync(r => r.Id == leaveRequestId, ct);
        return request ?? throw new EntityNotFoundException(nameof(LeaveRequest), leaveRequestId);
    }

    private async Task<List<(LeaveBalance Balance, decimal Days)>> LoadAllocatedBalancesAsync(LeaveRequest request, CancellationToken ct)
    {
        var result = new List<(LeaveBalance, decimal)>();
        IReadOnlySet<DateOnly> holidays = await LeaveDayAllocator.LoadHolidaysAsync(_db, request.StartDate, request.EndDate, ct);
        foreach ((int year, decimal days) in LeaveDayAllocator.Allocate(request.StartDate, request.EndDate, request.Days, holidays))
        {
            result.Add((await LoadBalanceAsync(request.EmployeeId, request.LeaveTypeId, year, ct), days));
        }
        return result;
    }

    private async Task<LeaveBalance> LoadBalanceAsync(Guid employeeId, Guid leaveTypeId, int year, CancellationToken ct)
    {
        LeaveBalance? balance = await _db.LeaveBalances.FirstOrDefaultAsync(
            b => b.EmployeeId == employeeId && b.LeaveTypeId == leaveTypeId && b.Year == year, ct);
        return balance ?? throw new EntityNotFoundException(
            nameof(LeaveBalance), $"employee {employeeId}, leave type {leaveTypeId}, year {year}");
    }

    public Task<LeaveRequest> RequestAsync(Guid employeeId, Guid leaveTypeId, DateOnly startDate, DateOnly endDate,
        string? reason, CancellationToken cancellationToken = default)
    {
        if (endDate < startDate)
        {
            throw new InvalidLeaveRequestException($"End date {endDate:yyyy-MM-dd} is before start date {startDate:yyyy-MM-dd}.");
        }
        if (reason is not null && reason.Length > 1000)
        {
            throw new InvalidLeaveRequestException($"Reason may be at most 1000 characters; got {reason.Length}.");
        }
        if (LeaveDayAllocator.CountWorkingDays(startDate, endDate) == 0)
        {
            throw new InvalidLeaveRequestException(
                $"The range {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd} contains no working days.");
        }

        return TransactionRunner.ExecuteAsync(_db, nameof(RequestAsync), IsolationLevel.Serializable, async ct =>
        {
            await EmployeeGuard.EnsureActiveAsync(_db, employeeId, ct);
            IReadOnlySet<DateOnly> holidays = await LeaveDayAllocator.LoadHolidaysAsync(_db, startDate, endDate, ct);
            int workingDays = LeaveDayAllocator.CountWorkingDays(startDate, endDate, holidays);
            if (workingDays == 0)
            {
                throw new InvalidLeaveRequestException(
                    $"The range {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd} contains no working days (weekends and holidays excluded).");
            }
            if (!await _db.LeaveTypes.AnyAsync(t => t.Id == leaveTypeId, ct))
            {
                throw new EntityNotFoundException(nameof(LeaveType), leaveTypeId);
            }

            bool overlaps = await _db.LeaveRequests.AnyAsync(r =>
                r.EmployeeId == employeeId
                && (r.Status == LeaveRequestStatus.Pending || r.Status == LeaveRequestStatus.Approved)
                && r.StartDate <= endDate && r.EndDate >= startDate, ct);
            if (overlaps)
            {
                throw new InvalidLeaveRequestException(
                    $"Employee '{employeeId}' already has a Pending or Approved leave request overlapping {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd}.");
            }

            var request = new LeaveRequest
            {
                EmployeeId = employeeId,
                LeaveTypeId = leaveTypeId,
                StartDate = startDate,
                EndDate = endDate,
                Days = workingDays,
                Reason = reason,
                Status = LeaveRequestStatus.Pending,
            };

            foreach ((int year, decimal days) in LeaveDayAllocator.Allocate(startDate, endDate, request.Days, holidays))
            {
                LeaveBalance balance = await LoadBalanceAsync(employeeId, leaveTypeId, year, ct);
                if (balance.Balance < days)
                {
                    throw new InsufficientLeaveBalanceException(request.Id, balance.Balance, days);
                }
            }

            _db.LeaveRequests.Add(request);
            await _db.SaveChangesAsync(ct);
            return request;
        }, cancellationToken);
    }

    public Task<LeaveRequest> RejectAsync(Guid leaveRequestId, Guid approverId, CancellationToken cancellationToken = default)
    {
        return TransactionRunner.ExecuteAsync(_db, nameof(RejectAsync), IsolationLevel.ReadCommitted, async ct =>
        {
            LeaveRequest request = await LoadRequestAsync(leaveRequestId, ct);
            if (request.Status != LeaveRequestStatus.Pending)
            {
                throw new InvalidStateTransitionException(
                    $"Leave request '{leaveRequestId}' is {request.Status}; only Pending requests can be rejected.");
            }
            await EmployeeGuard.EnsureActiveAsync(_db, approverId, ct);

            request.Status = LeaveRequestStatus.Rejected;
            request.ReviewedById = approverId;
            request.ReviewedAt = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(ct);
            return request;
        }, cancellationToken);
    }

    public async Task<PagedResult<LeaveRequest>> ListRequestsAsync(Guid? employeeId, LeaveRequestStatus? status,
        int page = 1, int pageSize = 50, CancellationToken cancellationToken = default)
    {
        Paging.Validate(page, pageSize);
        IQueryable<LeaveRequest> query = _db.LeaveRequests.AsNoTracking();
        if (employeeId.HasValue) query = query.Where(r => r.EmployeeId == employeeId.Value);
        if (status.HasValue) query = query.Where(r => r.Status == status.Value);

        int total = await query.CountAsync(cancellationToken);
        List<LeaveRequest> items = await query
            .OrderByDescending(r => r.StartDate).ThenBy(r => r.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<LeaveRequest>(items, page, pageSize, total);
    }

    public async Task<LeaveRequest> GetRequestAsync(Guid leaveRequestId, CancellationToken cancellationToken = default)
    {
        return await _db.LeaveRequests.AsNoTracking().FirstOrDefaultAsync(r => r.Id == leaveRequestId, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(LeaveRequest), leaveRequestId);
    }

    public async Task<IReadOnlyList<LeaveBalance>> GetBalancesAsync(Guid employeeId, int? year = null, CancellationToken cancellationToken = default)
    {
        IQueryable<LeaveBalance> query = _db.LeaveBalances.AsNoTracking().Where(b => b.EmployeeId == employeeId);
        if (year.HasValue) query = query.Where(b => b.Year == year.Value);
        return await query.OrderByDescending(b => b.Year).ThenBy(b => b.LeaveTypeId).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<LeaveType>> ListLeaveTypesAsync(CancellationToken cancellationToken = default)
    {
        return await _db.LeaveTypes.AsNoTracking().OrderBy(t => t.Name).ToListAsync(cancellationToken);
    }
}
