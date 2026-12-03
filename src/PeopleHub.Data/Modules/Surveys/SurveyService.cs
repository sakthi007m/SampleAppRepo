using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Surveys;

public interface ISurveyService
{
    Task<IReadOnlyList<SurveyDto>> ListAsync(SurveyStatus? status, CancellationToken ct = default);
    Task<SurveyDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<SurveyDto> CreateAsync(CreateSurveyInput input, CancellationToken ct = default);
    Task<SurveyDto> OpenAsync(Guid id, CancellationToken ct = default);
    Task<SurveyDto> CloseAsync(Guid id, CancellationToken ct = default);
    Task<SurveyResponseDto> SubmitResponseAsync(Guid surveyId, SubmitSurveyResponseInput input, CancellationToken ct = default);
    Task<SurveyEnpsResult> GetEnpsAsync(Guid surveyId, CancellationToken ct = default);
}

public sealed class SurveyService : ISurveyService
{
    private readonly PeopleHubDbContext _db;

    public SurveyService(PeopleHubDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<IReadOnlyList<SurveyDto>> ListAsync(SurveyStatus? status, CancellationToken ct = default)
    {
        IQueryable<Survey> query = _db.Surveys.AsNoTracking();
        if (status is SurveyStatus s) query = query.Where(x => x.Status == s);
        List<Survey> surveys = await query.OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
        var result = new List<SurveyDto>();
        foreach (var survey in surveys)
        {
            result.Add(await ToDtoAsync(survey, ct));
        }
        return result;
    }

    public async Task<SurveyDto> GetAsync(Guid id, CancellationToken ct = default)
    {
        Survey survey = await _db.Surveys.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(Survey), id);
        return await ToDtoAsync(survey, ct);
    }

    public async Task<SurveyDto> CreateAsync(CreateSurveyInput input, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.Title) || input.Title.Trim().Length > 200)
        {
            throw new PeopleHubDomainException("Survey title is required and may be at most 200 characters.");
        }
        if (input.Questions is null || input.Questions.Count == 0)
        {
            throw new PeopleHubDomainException("A survey needs at least one question.");
        }
        if (input.OpensOn is DateOnly opens && input.ClosesOn is DateOnly closes && closes < opens)
        {
            throw new PeopleHubDomainException("closesOn must not be before opensOn.");
        }

        var survey = new Survey
        {
            Title = input.Title.Trim(), Description = input.Description?.Trim(),
            OpensOn = input.OpensOn, ClosesOn = input.ClosesOn, Status = SurveyStatus.Draft,
        };
        _db.Surveys.Add(survey);

        int order = 1;
        foreach (var question in input.Questions)
        {
            if (string.IsNullOrWhiteSpace(question.Text) || question.Text.Trim().Length > 500)
            {
                throw new PeopleHubDomainException("Question text is required and may be at most 500 characters.");
            }
            _db.SurveyQuestions.Add(new SurveyQuestion
            {
                SurveyId = survey.Id, QuestionOrder = order++, Text = question.Text.Trim(), QuestionType = question.QuestionType,
            });
        }

        await _db.SaveChangesAsync(ct);
        return await ToDtoAsync(survey, ct);
    }

    public Task<SurveyDto> OpenAsync(Guid id, CancellationToken ct = default) => SetStatusAsync(id, SurveyStatus.Open, ct);

    public Task<SurveyDto> CloseAsync(Guid id, CancellationToken ct = default) => SetStatusAsync(id, SurveyStatus.Closed, ct);

    private async Task<SurveyDto> SetStatusAsync(Guid id, SurveyStatus status, CancellationToken ct)
    {
        Survey survey = await _db.Surveys.FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(Survey), id);
        survey.Status = status;
        await _db.SaveChangesAsync(ct);
        return await ToDtoAsync(survey, ct);
    }

    public async Task<SurveyResponseDto> SubmitResponseAsync(Guid surveyId, SubmitSurveyResponseInput input, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        Survey survey = await _db.Surveys.AsNoTracking().FirstOrDefaultAsync(s => s.Id == surveyId, ct)
            ?? throw new EntityNotFoundException(nameof(Survey), surveyId);
        if (survey.Status != SurveyStatus.Open)
        {
            throw new SurveyNotOpenException(surveyId);
        }
        if (!await _db.Employees.AnyAsync(e => e.Id == input.EmployeeId, ct))
        {
            throw new EntityNotFoundException(nameof(Employee), input.EmployeeId);
        }
        if (await _db.SurveyResponses.AnyAsync(r => r.SurveyId == surveyId && r.EmployeeId == input.EmployeeId, ct))
        {
            throw new DuplicateSurveyResponseException(surveyId, input.EmployeeId);
        }

        List<SurveyQuestion> questions = await _db.SurveyQuestions.AsNoTracking()
            .Where(q => q.SurveyId == surveyId).ToListAsync(ct);
        var questionIds = questions.Select(q => q.Id).ToHashSet();

        var response = new SurveyResponse { SurveyId = surveyId, EmployeeId = input.EmployeeId, SubmittedAt = DateTimeOffset.UtcNow };
        _db.SurveyResponses.Add(response);

        foreach (var answer in input.Answers ?? new List<SurveyAnswerInput>())
        {
            if (!questionIds.Contains(answer.QuestionId))
            {
                throw new EntityNotFoundException(nameof(SurveyQuestion), answer.QuestionId);
            }
            SurveyQuestion question = questions.Single(q => q.Id == answer.QuestionId);
            if (question.QuestionType is SurveyQuestionType.Rating or SurveyQuestionType.Enps
                && answer.RatingValue is int rating && (rating < 0 || rating > 10))
            {
                throw new PeopleHubDomainException($"Rating for question '{question.Text}' must be between 0 and 10.");
            }
            _db.SurveyAnswers.Add(new SurveyAnswer
            {
                ResponseId = response.Id, QuestionId = answer.QuestionId,
                TextValue = answer.TextValue, RatingValue = answer.RatingValue,
            });
        }

        await _db.SaveChangesAsync(ct);
        return new SurveyResponseDto(response.Id, response.SurveyId, response.EmployeeId, response.SubmittedAt);
    }

    public async Task<SurveyEnpsResult> GetEnpsAsync(Guid surveyId, CancellationToken ct = default)
    {
        if (!await _db.Surveys.AsNoTracking().AnyAsync(s => s.Id == surveyId, ct))
        {
            throw new EntityNotFoundException(nameof(Survey), surveyId);
        }

        List<int> ratings = await (
            from question in _db.SurveyQuestions.AsNoTracking()
            where question.SurveyId == surveyId && question.QuestionType == SurveyQuestionType.Enps
            join answer in _db.SurveyAnswers.AsNoTracking() on question.Id equals answer.QuestionId
            where answer.RatingValue != null
            select answer.RatingValue!.Value
        ).ToListAsync(ct);

        int promoters = ratings.Count(r => r >= 9);
        int detractors = ratings.Count(r => r <= 6);
        int passives = ratings.Count - promoters - detractors;
        double? score = ratings.Count == 0 ? null : (promoters - detractors) * 100.0 / ratings.Count;
        return new SurveyEnpsResult(ratings.Count, promoters, passives, detractors, score);
    }

    private async Task<SurveyDto> ToDtoAsync(Survey survey, CancellationToken ct)
    {
        List<SurveyQuestion> questions = await _db.SurveyQuestions.AsNoTracking()
            .Where(q => q.SurveyId == survey.Id).OrderBy(q => q.QuestionOrder).ToListAsync(ct);
        return new SurveyDto(
            survey.Id, survey.Title, survey.Description, survey.Status, survey.OpensOn, survey.ClosesOn,
            questions.Select(q => new SurveyQuestionDto(q.Id, q.QuestionOrder, q.Text, q.QuestionType)).ToList());
    }
}
