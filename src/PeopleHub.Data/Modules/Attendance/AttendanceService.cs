using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Attendance;

public interface IAttendanceService
{
    Task<AttendanceDayDto> CheckInAsync(Guid employeeId, CancellationToken ct = default);
    Task<AttendanceDayDto> CheckOutAsync(Guid employeeId, CancellationToken ct = default);
    Task<AttendanceDayDto?> GetDailyAsync(Guid employeeId, DateOnly date, CancellationToken ct = default);
    Task<AttendanceMonthlySummaryDto> GetMonthlySummaryAsync(Guid employeeId, int year, int month, CancellationToken ct = default);
    Task<PagedResult<AttendanceDayDto>> GetHistoryAsync(Guid employeeId, DateOnly? from, DateOnly? to, int page, int pageSize, CancellationToken ct = default);
    Task<AttendanceCorrectionDto> RequestCorrectionAsync(AttendanceCorrectionRequestInput input, CancellationToken ct = default);
    Task<AttendanceCorrectionDto> ApproveCorrectionAsync(Guid correctionId, Guid reviewerId, string? note, CancellationToken ct = default);
    Task<AttendanceCorrectionDto> RejectCorrectionAsync(Guid correctionId, Guid reviewerId, string note, CancellationToken ct = default);
    Task<AttendanceCorrectionDto> GetCorrectionAsync(Guid correctionId, CancellationToken ct = default);
    Task<PagedResult<AttendanceCorrectionDto>> GetCorrectionsAsync(Guid? employeeId, AttendanceCorrectionStatus? status, int page, int pageSize, CancellationToken ct = default);
    Task<AttendanceDayDto> CorrectAsync(Guid attendanceId, AttendanceCorrection correction, CancellationToken ct = default);
    Task<PagedResult<AttendanceReportRow>> GetReportAsync(DateOnly from, DateOnly to, Guid? departmentId, int page, int pageSize, CancellationToken ct = default);
    Task<IReadOnlyList<AttendanceReportRow>> GetReportAllAsync(DateOnly from, DateOnly to, Guid? departmentId, CancellationToken ct = default);
}

public sealed class AttendanceService : IAttendanceService
{
    public const int MaxReportDays = 366;
    public const int MaxCsvRows = 50_000;

    private readonly PeopleHubDbContext _db;
    private readonly AttendanceOptions _options;
    private readonly TimeProvider _time;

    public AttendanceService(PeopleHubDbContext db, IOptions<AttendanceOptions> options, TimeProvider? time = null)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _time = time ?? TimeProvider.System;
    }

    public Task<AttendanceDayDto> CheckInAsync(Guid employeeId, CancellationToken ct = default)
    {
        return TransactionRunner.ExecuteAsync(_db, nameof(CheckInAsync), IsolationLevel.ReadCommitted, async token =>
        {
            await EmployeeGuard.EnsureActiveAsync(_db, employeeId, token);

            DateTimeOffset now = _time.GetUtcNow();
            var today = DateOnly.FromDateTime(now.UtcDateTime);

            bool hasOpen = await _db.Attendance.AnyAsync(a => a.EmployeeId == employeeId && a.CheckIn != null && a.CheckOut == null, token);
            if (hasOpen)
            {
                throw new AttendanceAlreadyCheckedInException(employeeId, "an open check-in already exists.");
            }
            bool hasToday = await _db.Attendance.AnyAsync(a => a.EmployeeId == employeeId && a.Date == today, token);
            if (hasToday)
            {
                throw new AttendanceAlreadyCheckedInException(employeeId, $"attendance for {today:yyyy-MM-dd} is already recorded.");
            }

            var record = new AttendanceRecord { EmployeeId = employeeId, Date = today, CheckIn = now, Status = AttendanceStatus.Present };
            _db.Attendance.Add(record);
            try
            {
                await _db.SaveChangesAsync(token);
            }
            catch (DbUpdateException ex) when (DbErrorClassifier.IsUniqueViolation(ex))
            {
                throw new AttendanceAlreadyCheckedInException(employeeId, $"attendance for {today:yyyy-MM-dd} is already recorded.");
            }
            return ToDto(record, await HolidaysAsync(today, today, token));
        }, ct);
    }

    public Task<AttendanceDayDto> CheckOutAsync(Guid employeeId, CancellationToken ct = default)
    {
        return TransactionRunner.ExecuteAsync(_db, nameof(CheckOutAsync), IsolationLevel.Serializable, async token =>
        {
            await EmployeeGuard.EnsureActiveAsync(_db, employeeId, token);

            AttendanceRecord record = await _db.Attendance
                .Where(a => a.EmployeeId == employeeId && a.CheckIn != null && a.CheckOut == null)
                .OrderByDescending(a => a.Date)
                .FirstOrDefaultAsync(token)
                ?? throw new NoOpenCheckInException(employeeId);

            DateTimeOffset now = _time.GetUtcNow();
            if (now < record.CheckIn!.Value)
            {
                throw new InvalidAttendanceException($"Check-out time {now:O} is before check-in time {record.CheckIn:O}.");
            }

            record.CheckOut = now;
            await _db.SaveChangesAsync(token);
            return ToDto(record, await HolidaysAsync(record.Date, record.Date, token));
        }, ct);
    }

    public async Task<AttendanceDayDto?> GetDailyAsync(Guid employeeId, DateOnly date, CancellationToken ct = default)
    {
        await EnsureEmployeeExistsAsync(employeeId, ct);
        AttendanceRecord? record = await _db.Attendance.AsNoTracking()
            .FirstOrDefaultAsync(a => a.EmployeeId == employeeId && a.Date == date, ct);
        return record is null ? null : ToDto(record, await HolidaysAsync(date, date, ct));
    }

    public async Task<AttendanceMonthlySummaryDto> GetMonthlySummaryAsync(Guid employeeId, int year, int month, CancellationToken ct = default)
    {
        if (year < 1900 || year > 9999) throw new InvalidAttendanceException("Year must be between 1900 and 9999.");
        if (month < 1 || month > 12) throw new InvalidAttendanceException("Month must be between 1 and 12.");
        await EnsureEmployeeExistsAsync(employeeId, ct);

        var first = new DateOnly(year, month, 1);
        DateOnly last = first.AddMonths(1).AddDays(-1);
        List<AttendanceRecord> records = await _db.Attendance.AsNoTracking()
            .Where(a => a.EmployeeId == employeeId && a.Date >= first && a.Date <= last)
            .ToListAsync(ct);

        HashSet<DateOnly> holidays = await HolidaysAsync(first, last, ct);
        List<AttendanceDayDto> days = records.Select(r => ToDto(r, holidays)).ToList();
        decimal total = days.Sum(d => d.WorkingHours ?? 0m);
        decimal overtime = days.Sum(d => d.OvertimeHours ?? 0m);
        int completed = days.Count(d => d.WorkingHours is not null);
        var statusCounts = records.GroupBy(r => r.Status).ToDictionary(g => g.Key, g => g.Count());

        return new AttendanceMonthlySummaryDto(
            employeeId, year, month, days.Count,
            days.Count(d => d.IsWeekend), days.Count(d => d.IsOpen),
            total, overtime, completed == 0 ? 0m : Math.Round(total / completed, 2),
            statusCounts, days.Count(d => d.IsHoliday));
    }

    public async Task<PagedResult<AttendanceDayDto>> GetHistoryAsync(
        Guid employeeId, DateOnly? from, DateOnly? to, int page, int pageSize, CancellationToken ct = default)
    {
        Paging.Validate(page, pageSize);
        if (from is not null && to is not null && from > to)
        {
            throw new InvalidAttendanceException("'from' must not be after 'to'.");
        }
        await EnsureEmployeeExistsAsync(employeeId, ct);

        IQueryable<AttendanceRecord> query = _db.Attendance.AsNoTracking().Where(a => a.EmployeeId == employeeId);
        if (from is DateOnly start) query = query.Where(a => a.Date >= start);
        if (to is DateOnly end) query = query.Where(a => a.Date <= end);

        int total = await query.CountAsync(ct);
        List<AttendanceRecord> rows = await query
            .OrderByDescending(a => a.Date).ThenBy(a => a.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);
        HashSet<DateOnly> holidays = rows.Count == 0 ? new() : await HolidaysAsync(rows.Min(r => r.Date), rows.Max(r => r.Date), ct);
        return new PagedResult<AttendanceDayDto>(rows.Select(r => ToDto(r, holidays)).ToList(), page, pageSize, total);
    }

    public Task<AttendanceDayDto> CorrectAsync(Guid attendanceId, AttendanceCorrection correction, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(correction);
        if (string.IsNullOrWhiteSpace(correction.Reason))
        {
            throw new InvalidAttendanceException("A correction requires a reason.");
        }
        if (correction.CheckIn is null && correction.CheckOut is null && correction.Status is null)
        {
            throw new InvalidAttendanceException("A correction must change check-in, check-out or status.");
        }

        return TransactionRunner.ExecuteAsync(_db, nameof(CorrectAsync), IsolationLevel.ReadCommitted, async token =>
        {
            AttendanceRecord record = await _db.Attendance.FirstOrDefaultAsync(a => a.Id == attendanceId, token)
                ?? throw new EntityNotFoundException(nameof(AttendanceRecord), attendanceId);
            if (correction.ReviewerId is Guid reviewerId)
            {
                await EmployeeGuard.EnsureActiveAsync(_db, reviewerId, token);
            }

            ApplyTimes(record, correction.CheckIn, correction.CheckOut);
            if (correction.Status is AttendanceStatus status) record.Status = status;

            // The table requires a requested time; a status-only correction has no row and is covered by the audit log.
            if (record.CheckIn is not null || record.CheckOut is not null)
            {
                _db.AttendanceCorrections.Add(new AttendanceCorrectionRequest
                {
                    EmployeeId = record.EmployeeId,
                    AttendanceRecordId = record.Id,
                    Date = record.Date,
                    RequestedCheckIn = correction.CheckIn?.ToUniversalTime() ?? record.CheckIn,
                    RequestedCheckOut = correction.CheckOut?.ToUniversalTime() ?? record.CheckOut,
                    Reason = correction.Reason.Trim(),
                    Status = AttendanceCorrectionStatus.Approved,
                    ReviewerId = correction.ReviewerId,
                    ReviewNote = "Direct manager correction",
                    ReviewedAt = _time.GetUtcNow(),
                });
            }
            await _db.SaveChangesAsync(token);
            return ToDto(record, await HolidaysAsync(record.Date, record.Date, token));
        }, ct);
    }

    public async Task<AttendanceCorrectionDto> RequestCorrectionAsync(AttendanceCorrectionRequestInput input, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.Reason) || input.Reason.Length > 1000)
        {
            throw new InvalidAttendanceException("A correction reason of 1 to 1000 characters is required.");
        }
        if (input.RequestedCheckIn is null && input.RequestedCheckOut is null)
        {
            throw new InvalidAttendanceException("A correction must request a check-in or a check-out time.");
        }
        if (input.RequestedCheckIn is { } ci && input.RequestedCheckOut is { } co && co < ci)
        {
            throw new InvalidAttendanceException("Requested check-out must not be before check-in.");
        }
        if (input.Date > DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime))
        {
            throw new InvalidAttendanceException("Corrections cannot be requested for a future date.");
        }

        return await TransactionRunner.ExecuteAsync(_db, nameof(RequestCorrectionAsync), IsolationLevel.Serializable, async token =>
        {
            await EmployeeGuard.EnsureActiveAsync(_db, input.EmployeeId, token);
            bool pending = await _db.AttendanceCorrections.AnyAsync(c =>
                c.EmployeeId == input.EmployeeId && c.Date == input.Date && c.Status == AttendanceCorrectionStatus.Pending, token);
            if (pending)
            {
                throw new InvalidStateTransitionException($"A pending correction already exists for {input.Date:yyyy-MM-dd}.");
            }

            Guid? recordId = await _db.Attendance
                .Where(a => a.EmployeeId == input.EmployeeId && a.Date == input.Date)
                .Select(a => (Guid?)a.Id).FirstOrDefaultAsync(token);
            var request = new AttendanceCorrectionRequest
            {
                EmployeeId = input.EmployeeId,
                AttendanceRecordId = recordId,
                Date = input.Date,
                RequestedCheckIn = input.RequestedCheckIn?.ToUniversalTime(),
                RequestedCheckOut = input.RequestedCheckOut?.ToUniversalTime(),
                Reason = input.Reason.Trim(),
            };
            _db.AttendanceCorrections.Add(request);
            await _db.SaveChangesAsync(token);
            return ToDto(request);
        }, ct);
    }

    public Task<AttendanceCorrectionDto> ApproveCorrectionAsync(Guid correctionId, Guid reviewerId, string? note, CancellationToken ct = default) =>
        ReviewAsync(correctionId, reviewerId, note, approve: true, nameof(ApproveCorrectionAsync), ct);

    public Task<AttendanceCorrectionDto> RejectCorrectionAsync(Guid correctionId, Guid reviewerId, string note, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(note))
        {
            throw new InvalidAttendanceException("A rejection requires a note.");
        }
        return ReviewAsync(correctionId, reviewerId, note, approve: false, nameof(RejectCorrectionAsync), ct);
    }

    private Task<AttendanceCorrectionDto> ReviewAsync(
        Guid correctionId, Guid reviewerId, string? note, bool approve, string operation, CancellationToken ct)
    {
        if (note is not null && note.Length > 1000)
        {
            throw new InvalidAttendanceException("The review note may be at most 1000 characters.");
        }

        return TransactionRunner.ExecuteAsync(_db, operation, IsolationLevel.Serializable, async token =>
        {
            AttendanceCorrectionRequest request = await _db.AttendanceCorrections.FirstOrDefaultAsync(c => c.Id == correctionId, token)
                ?? throw new EntityNotFoundException(nameof(AttendanceCorrectionRequest), correctionId);
            if (request.Status != AttendanceCorrectionStatus.Pending)
            {
                throw new InvalidStateTransitionException($"Correction '{correctionId}' is {request.Status}; only Pending corrections can be reviewed.");
            }
            await EmployeeGuard.EnsureActiveAsync(_db, reviewerId, token);
            if (reviewerId == request.EmployeeId)
            {
                throw new CorrectionSelfReviewNotAllowedException(correctionId, reviewerId);
            }

            if (approve)
            {
                AttendanceRecord? record = await _db.Attendance
                    .FirstOrDefaultAsync(a => a.EmployeeId == request.EmployeeId && a.Date == request.Date, token);
                if (record is null)
                {
                    record = new AttendanceRecord { EmployeeId = request.EmployeeId, Date = request.Date, Status = AttendanceStatus.Present };
                    _db.Attendance.Add(record);
                }
                ApplyTimes(record, request.RequestedCheckIn, request.RequestedCheckOut);
                request.AttendanceRecordId = record.Id;
            }

            request.Status = approve ? AttendanceCorrectionStatus.Approved : AttendanceCorrectionStatus.Rejected;
            request.ReviewerId = reviewerId;
            request.ReviewNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
            request.ReviewedAt = _time.GetUtcNow();
            await _db.SaveChangesAsync(token);
            return ToDto(request);
        }, ct);
    }

    public async Task<AttendanceCorrectionDto> GetCorrectionAsync(Guid correctionId, CancellationToken ct = default)
    {
        AttendanceCorrectionRequest request = await _db.AttendanceCorrections.AsNoTracking().FirstOrDefaultAsync(c => c.Id == correctionId, ct)
            ?? throw new EntityNotFoundException(nameof(AttendanceCorrectionRequest), correctionId);
        return ToDto(request);
    }

    public async Task<PagedResult<AttendanceCorrectionDto>> GetCorrectionsAsync(
        Guid? employeeId, AttendanceCorrectionStatus? status, int page, int pageSize, CancellationToken ct = default)
    {
        Paging.Validate(page, pageSize);
        IQueryable<AttendanceCorrectionRequest> query = _db.AttendanceCorrections.AsNoTracking();
        if (employeeId is Guid employee) query = query.Where(c => c.EmployeeId == employee);
        if (status is AttendanceCorrectionStatus s) query = query.Where(c => c.Status == s);

        int total = await query.CountAsync(ct);
        List<AttendanceCorrectionRequest> rows = await query
            .OrderByDescending(c => c.CreatedAt).ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PagedResult<AttendanceCorrectionDto>(rows.Select(ToDto).ToList(), page, pageSize, total);
    }

    // Merges the supplied instants over the record and validates the result before it is saved.
    private static void ApplyTimes(AttendanceRecord record, DateTimeOffset? checkIn, DateTimeOffset? checkOut)
    {
        DateTimeOffset? newIn = checkIn?.ToUniversalTime() ?? record.CheckIn;
        DateTimeOffset? newOut = checkOut?.ToUniversalTime() ?? record.CheckOut;
        if (newIn is not null && newOut is not null && newOut < newIn)
        {
            throw new InvalidAttendanceException("Corrected check-out must not be before check-in.");
        }
        if (newIn is null && newOut is not null)
        {
            throw new InvalidAttendanceException("A check-out requires a check-in.");
        }
        record.CheckIn = newIn;
        record.CheckOut = newOut;
    }

    private static AttendanceCorrectionDto ToDto(AttendanceCorrectionRequest c) => new(
        c.Id, c.EmployeeId, c.AttendanceRecordId, c.Date, c.RequestedCheckIn, c.RequestedCheckOut, c.Reason,
        c.Status, c.ReviewerId, c.ReviewNote, c.ReviewedAt, c.CreatedAt);

    public async Task<PagedResult<AttendanceReportRow>> GetReportAsync(
        DateOnly from, DateOnly to, Guid? departmentId, int page, int pageSize, CancellationToken ct = default)
    {
        Paging.Validate(page, pageSize);
        IQueryable<ReportProjection> query = ReportQuery(from, to, departmentId);
        int total = await query.CountAsync(ct);
        List<ReportProjection> rows = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        HashSet<DateOnly> holidays = await HolidaysAsync(from, to, ct);
        return new PagedResult<AttendanceReportRow>(rows.Select(r => ToReportRow(r, holidays)).ToList(), page, pageSize, total);
    }

    public async Task<IReadOnlyList<AttendanceReportRow>> GetReportAllAsync(
        DateOnly from, DateOnly to, Guid? departmentId, CancellationToken ct = default)
    {
        List<ReportProjection> rows = await ReportQuery(from, to, departmentId).Take(MaxCsvRows + 1).ToListAsync(ct);
        if (rows.Count > MaxCsvRows)
        {
            throw new InvalidAttendanceException($"The report exceeds {MaxCsvRows} rows; narrow the date range or department.");
        }
        HashSet<DateOnly> holidays = await HolidaysAsync(from, to, ct);
        return rows.Select(r => ToReportRow(r, holidays)).ToList();
    }

    private sealed record ReportProjection(
        Guid EmployeeId, string Code, string FirstName, string LastName, Guid DepartmentId, DateOnly Date,
        DateTimeOffset? CheckIn, DateTimeOffset? CheckOut, AttendanceStatus Status);

    private IQueryable<ReportProjection> ReportQuery(DateOnly from, DateOnly to, Guid? departmentId)
    {
        if (from > to) throw new InvalidAttendanceException("'from' must not be after 'to'.");
        if (to.DayNumber - from.DayNumber + 1 > MaxReportDays)
        {
            throw new InvalidAttendanceException($"The report range must not exceed {MaxReportDays} days.");
        }

        IQueryable<AttendanceRecord> records = _db.Attendance.AsNoTracking().Where(a => a.Date >= from && a.Date <= to);
        IQueryable<Employee> employees = _db.Employees.AsNoTracking();
        if (departmentId is Guid department) employees = employees.Where(e => e.DepartmentId == department);

        return records
            .Join(employees, a => a.EmployeeId, e => e.Id, (a, e) => new { a, e })
            .OrderBy(x => x.a.Date).ThenBy(x => x.e.Code).ThenBy(x => x.e.Id)
            .Select(x => new ReportProjection(
                x.e.Id, x.e.Code, x.e.FirstName, x.e.LastName, x.e.DepartmentId, x.a.Date, x.a.CheckIn, x.a.CheckOut, x.a.Status));
    }

    private AttendanceReportRow ToReportRow(ReportProjection r, HashSet<DateOnly> holidays)
    {
        (decimal? hours, decimal? overtime) = Calculate(r.Date, r.CheckIn, r.CheckOut, holidays);
        return new AttendanceReportRow(
            r.EmployeeId, r.Code, $"{r.FirstName} {r.LastName}", r.DepartmentId, r.Date, r.CheckIn, r.CheckOut, r.Status, hours, overtime);
    }

    private AttendanceDayDto ToDto(AttendanceRecord r, HashSet<DateOnly> holidays)
    {
        (decimal? hours, decimal? overtime) = Calculate(r.Date, r.CheckIn, r.CheckOut, holidays);
        return new AttendanceDayDto(
            r.Id, r.EmployeeId, r.Date, r.CheckIn, r.CheckOut, r.Status, hours, overtime,
            IsWeekend(r.Date), r.CheckIn is not null && r.CheckOut is null, holidays.Contains(r.Date));
    }

    private async Task<HashSet<DateOnly>> HolidaysAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        (await _db.Holidays.AsNoTracking().Where(h => h.Date >= from && h.Date <= to).Select(h => h.Date).ToListAsync(ct)).ToHashSet();

    private async Task EnsureEmployeeExistsAsync(Guid employeeId, CancellationToken ct)
    {
        if (!await _db.Employees.AnyAsync(e => e.Id == employeeId, ct))
        {
            throw new EntityNotFoundException(nameof(Employee), employeeId);
        }
    }

    public bool IsWeekend(DateOnly date) => _options.WeekendDays.Contains(date.DayOfWeek);

    /// <summary>Hours between the UTC instants (2 decimals); overtime is everything on a weekend or holiday, else the excess over standard hours.</summary>
    private (decimal? Hours, decimal? Overtime) Calculate(DateOnly date, DateTimeOffset? checkIn, DateTimeOffset? checkOut, HashSet<DateOnly> holidays)
    {
        if (checkIn is null || checkOut is null) return (null, null);
        decimal hours = Math.Round((decimal)(checkOut.Value.UtcDateTime - checkIn.Value.UtcDateTime).Ticks / TimeSpan.TicksPerHour, 2);
        decimal overtime = IsWeekend(date) || holidays.Contains(date) ? hours : Math.Max(0m, hours - _options.StandardHours);
        return (hours, overtime);
    }
}
