using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Surveys;

public sealed record SurveyQuestionInput(string Text, SurveyQuestionType QuestionType);

public sealed record SurveyQuestionDto(Guid Id, int QuestionOrder, string Text, SurveyQuestionType QuestionType);

public sealed record SurveyDto(Guid Id, string Title, string? Description, SurveyStatus Status, DateOnly? OpensOn, DateOnly? ClosesOn, IReadOnlyList<SurveyQuestionDto> Questions);

public sealed record CreateSurveyInput(string Title, string? Description, DateOnly? OpensOn, DateOnly? ClosesOn, IReadOnlyList<SurveyQuestionInput> Questions);

public sealed record SurveyAnswerInput(Guid QuestionId, string? TextValue, int? RatingValue);

public sealed record SubmitSurveyResponseInput(Guid EmployeeId, IReadOnlyList<SurveyAnswerInput> Answers);

public sealed record SurveyResponseDto(Guid Id, Guid SurveyId, Guid EmployeeId, DateTimeOffset SubmittedAt);

/// <summary>eNPS = %Promoters(9-10) - %Detractors(0-6), from the survey's Enps-type question(s).</summary>
public sealed record SurveyEnpsResult(int ResponseCount, int Promoters, int Passives, int Detractors, double? Score);

/// <summary>The employee already responded to this survey (maps to 409).</summary>
public class DuplicateSurveyResponseException : InvalidStateTransitionException
{
    public DuplicateSurveyResponseException(Guid surveyId, Guid employeeId)
        : base($"Employee '{employeeId}' has already responded to survey '{surveyId}'.") { }
}

/// <summary>The survey is not Open, so responses cannot be submitted (maps to 409).</summary>
public class SurveyNotOpenException : InvalidStateTransitionException
{
    public SurveyNotOpenException(Guid surveyId) : base($"Survey '{surveyId}' is not open for responses.") { }
}
