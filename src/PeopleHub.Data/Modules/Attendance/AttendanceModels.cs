using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Attendance;

/// <summary>Bound to configuration section "Attendance".</summary>
public sealed class AttendanceOptions
{
    public const string SectionName = "Attendance";

    /// <summary>Hours per working day; hours above this count as overtime.</summary>
    public decimal StandardHours { get; set; } = 8m;

    /// <summary>Days on which every worked hour counts as overtime.</summary>
    public List<DayOfWeek> WeekendDays { get; set; } = new() { DayOfWeek.Saturday, DayOfWeek.Sunday };
}

/// <summary>One attendance day. Hours and OvertimeHours are null while the record is still open.</summary>
public sealed record AttendanceDayDto(
    Guid Id, Guid EmployeeId, DateOnly Date, DateTimeOffset? CheckIn, DateTimeOffset? CheckOut,
    AttendanceStatus Status, decimal? WorkingHours, decimal? OvertimeHours, bool IsWeekend, bool IsOpen,
    bool IsHoliday = false);

public sealed record AttendanceMonthlySummaryDto(
    Guid EmployeeId, int Year, int Month, int DaysRecorded, int WeekendDaysWorked, int OpenRecords,
    decimal TotalHours, decimal OvertimeHours, decimal AverageHoursPerDay,
    IReadOnlyDictionary<AttendanceStatus, int> StatusCounts, int HolidaysWorked = 0);

public sealed record AttendanceReportRow(
    Guid EmployeeId, string EmployeeCode, string EmployeeName, Guid DepartmentId, DateOnly Date,
    DateTimeOffset? CheckIn, DateTimeOffset? CheckOut, AttendanceStatus Status, decimal? WorkingHours, decimal? OvertimeHours);

/// <summary>Manager correction of a day's timestamps and/or status.</summary>
public sealed record AttendanceCorrection(DateTimeOffset? CheckIn, DateTimeOffset? CheckOut, AttendanceStatus? Status, string Reason, Guid? ReviewerId = null);

public sealed record AttendanceCorrectionRequestInput(
    Guid EmployeeId, DateOnly Date, DateTimeOffset? RequestedCheckIn, DateTimeOffset? RequestedCheckOut, string Reason);

public sealed record AttendanceCorrectionDto(
    Guid Id, Guid EmployeeId, Guid? AttendanceRecordId, DateOnly Date, DateTimeOffset? RequestedCheckIn,
    DateTimeOffset? RequestedCheckOut, string Reason, AttendanceCorrectionStatus Status, Guid? ReviewerId,
    string? ReviewNote, DateTimeOffset? ReviewedAt, DateTimeOffset CreatedAt);

public sealed record HolidayDto(Guid Id, DateOnly Date, string Name, string? Location);

public sealed record HolidayInput(DateOnly Date, string Name, string? Location);

/// <summary>A holiday already exists on that date (maps to 409).</summary>
public class DuplicateHolidayException : InvalidStateTransitionException
{
    public DuplicateHolidayException(DateOnly date) : base($"A holiday already exists on {date:yyyy-MM-dd}.") { }
}

/// <summary>A reviewer tried to review their own correction request (maps to 409).</summary>
public class CorrectionSelfReviewNotAllowedException : InvalidStateTransitionException
{
    public CorrectionSelfReviewNotAllowedException(Guid requestId, Guid employeeId)
        : base($"Employee '{employeeId}' cannot review their own attendance correction '{requestId}'.") { }
}

/// <summary>The employee already has an open or completed record that blocks a new check-in (maps to 409).</summary>
public class AttendanceAlreadyCheckedInException : InvalidStateTransitionException
{
    public AttendanceAlreadyCheckedInException(Guid employeeId, string detail)
        : base($"Employee '{employeeId}' cannot check in: {detail}")
    {
        EmployeeId = employeeId;
    }

    public Guid EmployeeId { get; }
}

/// <summary>Check-out requested without an open check-in (maps to 409).</summary>
public class NoOpenCheckInException : InvalidStateTransitionException
{
    public NoOpenCheckInException(Guid employeeId)
        : base($"Employee '{employeeId}' has no open check-in to check out of.")
    {
        EmployeeId = employeeId;
    }

    public Guid EmployeeId { get; }
}

/// <summary>Attendance input violates a business rule (maps to 400).</summary>
public class InvalidAttendanceException : PeopleHubDomainException
{
    public InvalidAttendanceException(string message) : base(message) { }
}
