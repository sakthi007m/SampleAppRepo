namespace PeopleHub.Data.Entities;

public class Survey : AuditableEntity
{
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public SurveyStatus Status { get; set; } = SurveyStatus.Draft;
    public DateOnly? OpensOn { get; set; }
    public DateOnly? ClosesOn { get; set; }
}

public class SurveyQuestion : Entity
{
    public Guid SurveyId { get; set; }
    public int QuestionOrder { get; set; }
    public string Text { get; set; } = string.Empty;
    public SurveyQuestionType QuestionType { get; set; }
}

/// <summary>One employee's completed response to a survey; one per (survey, employee).</summary>
public class SurveyResponse : AuditableEntity
{
    public Guid SurveyId { get; set; }
    public Guid EmployeeId { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
}

/// <summary>One answer within a response. RatingValue is used for Rating (1-5) and Enps (0-10)
/// questions; TextValue for Text questions.</summary>
public class SurveyAnswer : Entity
{
    public Guid ResponseId { get; set; }
    public Guid QuestionId { get; set; }
    public string? TextValue { get; set; }
    public int? RatingValue { get; set; }
}
