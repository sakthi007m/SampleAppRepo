namespace PeopleHub.Data.Entities;

public class Department : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public class Designation : AuditableEntity
{
    public string Title { get; set; } = string.Empty;
    public int Level { get; set; }
}

public class Employee : AuditableEntity, IVersioned
{
    public string Code { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public DateOnly HireDate { get; set; }
    public DateOnly? TerminationDate { get; set; }
    public EmployeeStatus Status { get; set; } = EmployeeStatus.Active;
    public Guid DepartmentId { get; set; }
    public Guid DesignationId { get; set; }
    public Guid? ManagerId { get; set; }
    public uint Version { get; set; }
}

public class AttendanceRecord : AuditableEntity
{
    public Guid EmployeeId { get; set; }
    public DateOnly Date { get; set; }
    public DateTimeOffset? CheckIn { get; set; }
    public DateTimeOffset? CheckOut { get; set; }
    public AttendanceStatus Status { get; set; } = AttendanceStatus.Present;
}
