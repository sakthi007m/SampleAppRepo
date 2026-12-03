using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Modules.Helpdesk;

public sealed record HelpdeskCaseDto(
    Guid Id, Guid RequesterId, Guid? AssigneeId, string Subject, string? Description, string Category,
    HelpdeskCasePriority Priority, HelpdeskCaseStatus Status, DateTimeOffset? ResolvedAt, DateTimeOffset CreatedAt);

public sealed record CreateHelpdeskCaseInput(Guid RequesterId, string Subject, string? Description, string Category, HelpdeskCasePriority Priority);

public sealed record HelpdeskCaseCommentDto(Guid Id, Guid CaseId, Guid AuthorId, string Body, DateTimeOffset CreatedAt);
