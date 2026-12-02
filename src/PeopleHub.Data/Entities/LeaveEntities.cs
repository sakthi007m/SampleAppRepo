namespace PeopleHub.Data.Entities;

public class LeaveType : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public decimal DefaultDaysPerYear { get; set; }
    public bool IsPaid { get; set; } = true;
}

public class LeaveBalance : AuditableEntity, IVersioned
{
    public Guid EmployeeId { get; set; }
    public Guid LeaveTypeId { get; set; }
    public int Year { get; set; }
    public decimal Balance { get; set; }
    public decimal Used { get; set; }
    public uint Version { get; set; }
}

public class LeaveRequest : AuditableEntity, IVersioned
{
    public Guid EmployeeId { get; set; }
    public Guid LeaveTypeId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal Days { get; set; }
    public string? Reason { get; set; }
    public LeaveRequestStatus Status { get; set; } = LeaveRequestStatus.Pending;
    public Guid? ReviewedById { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public Guid? CancelledById { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public uint Version { get; set; }
}
