namespace PeopleHub.Data.Entities;

public class HelpdeskCase : AuditableEntity
{
    public Guid RequesterId { get; set; }
    public Guid? AssigneeId { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Category { get; set; } = string.Empty;
    public HelpdeskCasePriority Priority { get; set; } = HelpdeskCasePriority.Medium;
    public HelpdeskCaseStatus Status { get; set; } = HelpdeskCaseStatus.Open;
    public DateTimeOffset? ResolvedAt { get; set; }
}

public class HelpdeskCaseComment : AuditableEntity
{
    public Guid CaseId { get; set; }
    public Guid AuthorId { get; set; }
    public string Body { get; set; } = string.Empty;
}
