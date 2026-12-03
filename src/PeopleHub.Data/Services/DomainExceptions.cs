namespace PeopleHub.Data.Services;

/// <summary>Base type for business-rule violations raised by the PeopleHub.Data services.</summary>
public class PeopleHubDomainException : Exception
{
    public PeopleHubDomainException(string message) : base(message) { }
    public PeopleHubDomainException(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>A required entity (request, balance, asset, ...) does not exist.</summary>
public class EntityNotFoundException : PeopleHubDomainException
{
    public EntityNotFoundException(string entityName, object key)
        : base($"{entityName} '{key}' was not found.")
    {
        EntityName = entityName;
        Key = key;
    }

    public string EntityName { get; }
    public object Key { get; }
}

/// <summary>The entity is not in a state that allows the requested operation.</summary>
public class InvalidStateTransitionException : PeopleHubDomainException
{
    public InvalidStateTransitionException(string message) : base(message) { }
}

/// <summary>The employee's leave balance is lower than the days requested.</summary>
public class InsufficientLeaveBalanceException : PeopleHubDomainException
{
    public InsufficientLeaveBalanceException(Guid leaveRequestId, decimal available, decimal requested)
        : base($"Leave request '{leaveRequestId}' needs {requested} day(s) but only {available} day(s) are available.")
    {
        LeaveRequestId = leaveRequestId;
        Available = available;
        Requested = requested;
    }

    public Guid LeaveRequestId { get; }
    public decimal Available { get; }
    public decimal Requested { get; }
}

/// <summary>A payroll run already exists for the requested period.</summary>
public class DuplicatePayrollRunException : PeopleHubDomainException
{
    public DuplicatePayrollRunException(int year, int month)
        : base($"A payroll run already exists for {year:D4}-{month:D2}.")
    {
        Year = year;
        Month = month;
    }

    public int Year { get; }
    public int Month { get; }
}

/// <summary>The asset already has an active (not returned) assignment or is not available.</summary>
public class AssetAlreadyAssignedException : PeopleHubDomainException
{
    public AssetAlreadyAssignedException(Guid assetId, string reason)
        : base($"Asset '{assetId}' cannot be assigned: {reason}")
    {
        AssetId = assetId;
    }

    public Guid AssetId { get; }
}

/// <summary>The employee exists but is not Active, so the operation is refused.</summary>
public class EmployeeNotActiveException : PeopleHubDomainException
{
    public EmployeeNotActiveException(Guid employeeId, string status)
        : base($"Employee '{employeeId}' is {status}; only Active employees can take part in this operation.")
    {
        EmployeeId = employeeId;
        Status = status;
    }

    public Guid EmployeeId { get; }
    public string Status { get; }
}

/// <summary>Timesheet input (week start, date, hours, task link, reason) violates a business rule.</summary>
public class InvalidTimesheetException : PeopleHubDomainException
{
    public InvalidTimesheetException(string message) : base(message) { }
}

/// <summary>The employee is not assigned to the project on the work date, so hours cannot be logged against it.</summary>
public class ProjectAssignmentRequiredException : PeopleHubDomainException
{
    public ProjectAssignmentRequiredException(Guid employeeId, Guid projectId, DateOnly workDate)
        : base($"Employee '{employeeId}' has no project assignment for project '{projectId}' on {workDate:yyyy-MM-dd}.")
    {
        EmployeeId = employeeId;
        ProjectId = projectId;
        WorkDate = workDate;
    }

    public Guid EmployeeId { get; }
    public Guid ProjectId { get; }
    public DateOnly WorkDate { get; }
}

/// <summary>Logging the hours would push the day's total above 24 hours.</summary>
public class DailyHoursExceededException : PeopleHubDomainException
{
    public DailyHoursExceededException(Guid timesheetId, DateOnly workDate, decimal resultingTotal)
        : base($"Timesheet '{timesheetId}' would have {resultingTotal} hours on {workDate:yyyy-MM-dd}; the maximum is 24.")
    {
        TimesheetId = timesheetId;
        WorkDate = workDate;
        ResultingTotal = resultingTotal;
    }

    public Guid TimesheetId { get; }
    public DateOnly WorkDate { get; }
    public decimal ResultingTotal { get; }
}

/// <summary>A reviewer tried to review their own timesheet.</summary>
public class SelfApprovalNotAllowedException : PeopleHubDomainException
{
    public SelfApprovalNotAllowedException(Guid timesheetId, Guid employeeId)
        : base($"Employee '{employeeId}' cannot review their own timesheet '{timesheetId}'.")
    {
        TimesheetId = timesheetId;
        EmployeeId = employeeId;
    }

    public Guid TimesheetId { get; }
    public Guid EmployeeId { get; }
}

/// <summary>An operation still hit concurrency conflicts after the maximum number of attempts.</summary>
public class ConcurrencyRetryExhaustedException : PeopleHubDomainException
{
    public ConcurrencyRetryExhaustedException(string operation, int attempts, Exception innerException)
        : base($"Operation '{operation}' failed after {attempts} attempts because of concurrent updates.", innerException)
    {
        Operation = operation;
        Attempts = attempts;
    }

    public string Operation { get; }
    public int Attempts { get; }
}

/// <summary>Leave request input (dates, reason, overlap) violates a business rule.</summary>
public class InvalidLeaveRequestException : PeopleHubDomainException
{
    public InvalidLeaveRequestException(string message) : base(message) { }
}

/// <summary>Asset input or state violates a business rule.</summary>
public class InvalidAssetException : PeopleHubDomainException
{
    public InvalidAssetException(string message) : base(message) { }
}

/// <summary>Another asset already uses the tag.</summary>
public class DuplicateAssetTagException : PeopleHubDomainException
{
    public DuplicateAssetTagException(string tag)
        : base($"An asset with tag '{tag}' already exists.")
    {
        Tag = tag;
    }

    public string Tag { get; }
}

/// <summary>Another tenant already uses the slug.</summary>
public class DuplicateTenantSlugException : PeopleHubDomainException
{
    public DuplicateTenantSlugException(string slug)
        : base($"A tenant with slug '{slug}' already exists.")
    {
        Slug = slug;
    }

    public string Slug { get; }
}

/// <summary>Another user account in the tenant already uses the email.</summary>
public class DuplicateUserEmailException : PeopleHubDomainException
{
    public DuplicateUserEmailException(string email)
        : base($"A user with email '{email}' already exists in this tenant.")
    {
        Email = email;
    }

    public string Email { get; }
}

/// <summary>A built-in role (Admin, HR, Manager, Employee) cannot be renamed or deleted.</summary>
public class SystemRoleImmutableException : PeopleHubDomainException
{
    public SystemRoleImmutableException(string roleName)
        : base($"'{roleName}' is a built-in role and cannot be renamed or deleted.")
    {
        RoleName = roleName;
    }

    public string RoleName { get; }
}

/// <summary>A role still has users assigned to it, or the change would leave the tenant with no
/// role able to manage roles/permissions.</summary>
public class RoleInUseException : PeopleHubDomainException
{
    public RoleInUseException(string message) : base(message) { }
}
