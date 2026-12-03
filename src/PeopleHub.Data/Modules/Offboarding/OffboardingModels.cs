using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Modules.Offboarding;

public sealed record OffboardingTaskView(
    Guid Id, Guid ChecklistId, Guid EmployeeId, string Title, string? Description,
    Guid? AssigneeId, DateOnly? DueDate, OnboardingTaskStatus Status, DateTimeOffset? CompletedAt, bool IsOverdue);

public sealed record OffboardingChecklistView(Guid Id, Guid EmployeeId, string Title, IReadOnlyList<OffboardingTaskView> Tasks);
