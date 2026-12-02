using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Modules.Recruitment;

public static class RecruitmentRules
{
    /// <summary>Duration used when a request does not give one (matches the column default).</summary>
    public const int InterviewSlotMinutes = 60;
    public const int MinInterviewMinutes = 5;
    public const int MaxInterviewMinutes = 480;

    private static readonly IReadOnlyDictionary<ApplicationStatus, ApplicationStatus[]> Transitions =
        new Dictionary<ApplicationStatus, ApplicationStatus[]>
        {
            [ApplicationStatus.Applied] = new[] { ApplicationStatus.Screening, ApplicationStatus.Rejected, ApplicationStatus.Withdrawn },
            [ApplicationStatus.Screening] = new[] { ApplicationStatus.Interviewing, ApplicationStatus.Rejected, ApplicationStatus.Withdrawn },
            [ApplicationStatus.Interviewing] = new[] { ApplicationStatus.Offered, ApplicationStatus.Rejected, ApplicationStatus.Withdrawn },
            [ApplicationStatus.Offered] = new[] { ApplicationStatus.Hired, ApplicationStatus.Rejected, ApplicationStatus.Withdrawn },
            [ApplicationStatus.Hired] = Array.Empty<ApplicationStatus>(),
            [ApplicationStatus.Rejected] = Array.Empty<ApplicationStatus>(),
            [ApplicationStatus.Withdrawn] = Array.Empty<ApplicationStatus>(),
        };

    public static bool CanTransition(ApplicationStatus from, ApplicationStatus to) => Transitions[from].Contains(to);

    public static IReadOnlyList<ApplicationStatus> NextStages(ApplicationStatus from) => Transitions[from];
}

// ---- Job openings ---------------------------------------------------------------------------------------

public sealed record JobOpeningInput(string Title, string? Description, Guid DepartmentId, Guid? DesignationId, int Positions);

public sealed record JobOpeningView(
    Guid Id, string Title, string? Description, Guid DepartmentId, Guid? DesignationId, int Positions,
    DateOnly OpenedOn, DateOnly? ClosedOn, JobOpeningStatus Status);

public sealed record JobOpeningFilter(JobOpeningStatus? Status = null, Guid? DepartmentId = null, string? Search = null);

// ---- Candidates -----------------------------------------------------------------------------------------

public sealed record CandidateInput(string FirstName, string LastName, string Email, string? Phone, string? ResumeUrl);

public sealed record CandidateView(Guid Id, string FirstName, string LastName, string Email, string? Phone, string? ResumeUrl);

// ---- Applications ---------------------------------------------------------------------------------------

public sealed record ApplicationView(
    Guid Id, Guid JobOpeningId, string JobTitle, Guid CandidateId, string CandidateName, string CandidateEmail,
    DateTimeOffset AppliedAt, ApplicationStatus Status, Guid? EmployeeId = null);

public sealed record ApplicationFilter(
    Guid? JobOpeningId = null, Guid? CandidateId = null, ApplicationStatus? Status = null);

/// <summary>Details needed to turn an accepted offer into an employee. Offer terms (salary etc.) have no schema yet.</summary>
public sealed record AcceptOfferInput(Guid? DesignationId, Guid? ManagerId, DateOnly? HireDate, string? EmployeeCode);

public sealed record ConvertedEmployeeView(Guid Id, string Code, string Email, string FirstName, string LastName, DateOnly HireDate);

/// <summary>Created is false when the offer had already been accepted and the existing employee is returned.</summary>
public sealed record OfferAcceptanceResult(
    ApplicationView Application, ConvertedEmployeeView Employee, bool Created, Guid? OfferId = null, Guid? OnboardingChecklistId = null);

// ---- Interviews -----------------------------------------------------------------------------------------

public sealed record InterviewView(
    Guid Id, Guid JobApplicationId, Guid InterviewerId, DateTimeOffset ScheduledAt, InterviewStatus Status,
    int? Score, string? Feedback, int DurationMinutes = RecruitmentRules.InterviewSlotMinutes);

public sealed record InterviewFilter(
    Guid? JobApplicationId = null, Guid? InterviewerId = null, InterviewStatus? Status = null,
    DateTimeOffset? From = null, DateTimeOffset? To = null);

// ---- Offers ---------------------------------------------------------------------------------------------

public sealed record OfferInput(Guid JobApplicationId, decimal Salary, string Currency, DateOnly StartDate, DateOnly ExpiresOn);

public sealed record OfferView(
    Guid Id, Guid JobApplicationId, decimal Salary, string Currency, DateOnly StartDate, DateOnly ExpiresOn, OfferStatus Status);

public sealed record OfferFilter(Guid? JobApplicationId = null, OfferStatus? Status = null);

// ---- Onboarding -----------------------------------------------------------------------------------------

public sealed record OnboardingTaskView(
    Guid Id, Guid ChecklistId, Guid EmployeeId, string Title, string? Description, Guid? AssigneeId, DateOnly? DueDate,
    OnboardingTaskStatus Status, DateTimeOffset? CompletedAt, bool IsOverdue);

public sealed record OnboardingChecklistView(
    Guid Id, Guid EmployeeId, Guid? JobApplicationId, string Title, IReadOnlyList<OnboardingTaskView> Tasks);

public sealed record OnboardingTaskFilter(
    Guid? EmployeeId = null, Guid? AssigneeId = null, OnboardingTaskStatus? Status = null, bool OverdueOnly = false);

// ---- Documents ------------------------------------------------------------------------------------------

/// <summary>Metadata only; StorageReference points at the file in external storage.</summary>
public sealed record DocumentInput(
    string DocumentType, string FileName, string StorageReference, string? ContentType, long? SizeBytes, Guid? UploadedById);

public sealed record DocumentView(
    Guid Id, Guid? CandidateId, Guid? EmployeeId, string DocumentType, string FileName, string StorageReference,
    string? ContentType, long? SizeBytes, Guid? UploadedById, DateTimeOffset CreatedAt);
