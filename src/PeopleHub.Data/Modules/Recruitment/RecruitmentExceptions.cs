using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Recruitment;

/// <summary>Recruitment input violates a business rule (400).</summary>
public class InvalidRecruitmentException : PeopleHubDomainException
{
    public InvalidRecruitmentException(string message) : base(message) { }
}

/// <summary>The interviewer already has a scheduled interview overlapping the requested slot (409).</summary>
public sealed class InterviewOverlapException : InvalidStateTransitionException
{
    public InterviewOverlapException(Guid interviewerId, DateTimeOffset scheduledAt, DateTimeOffset conflictingAt)
        : base($"Interviewer '{interviewerId}' already has an interview at {conflictingAt:u} that overlaps {scheduledAt:u}.")
    {
        InterviewerId = interviewerId;
    }

    public Guid InterviewerId { get; }
}

/// <summary>A candidate with the same email already exists (409).</summary>
public sealed class DuplicateCandidateException : InvalidStateTransitionException
{
    public DuplicateCandidateException(string email) : base($"A candidate with email '{email}' already exists.") { }
}

/// <summary>The candidate already applied to the job opening (409).</summary>
public sealed class DuplicateApplicationException : InvalidStateTransitionException
{
    public DuplicateApplicationException(Guid openingId, Guid candidateId)
        : base($"Candidate '{candidateId}' already applied to job opening '{openingId}'.") { }
}

/// <summary>An employee with the same email or code already exists, so the candidate cannot be converted (409).</summary>
public sealed class DuplicateEmployeeException : InvalidStateTransitionException
{
    public DuplicateEmployeeException(string field, string value)
        : base($"An employee with {field} '{value}' already exists.") { }
}

/// <summary>The offer's expiry date has passed, so it can no longer be accepted (409).</summary>
public sealed class OfferExpiredException : InvalidStateTransitionException
{
    public OfferExpiredException(Guid offerId, DateOnly expiresOn)
        : base($"Offer '{offerId}' expired on {expiresOn:yyyy-MM-dd}.")
    {
        OfferId = offerId;
    }

    public Guid OfferId { get; }
}
