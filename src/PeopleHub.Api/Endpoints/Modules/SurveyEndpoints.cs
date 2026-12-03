using System.ComponentModel.DataAnnotations;
using PeopleHub.Api.Auth;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Identity;
using PeopleHub.Data.Modules.Surveys;

namespace PeopleHub.Api.Endpoints.Modules;

public sealed record SurveyQuestionBody([property: Required, MaxLength(500)] string Text, [property: Required] SurveyQuestionType QuestionType);

public sealed record CreateSurveyBody(
    [property: Required, MaxLength(200)] string Title,
    [property: MaxLength(2000)] string? Description,
    DateOnly? OpensOn,
    DateOnly? ClosesOn,
    [property: Required, MinLength(1)] IReadOnlyList<SurveyQuestionBody> Questions);

public sealed record SurveyAnswerBody([property: Required] Guid QuestionId, string? TextValue, [property: Range(0, 10)] int? RatingValue);

public sealed record SubmitSurveyResponseBody([property: Required] Guid EmployeeId, IReadOnlyList<SurveyAnswerBody>? Answers);

public static class SurveyEndpoints
{
    public static WebApplication MapSurveyEndpoints(this WebApplication app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/surveys").WithTags("Surveys");

        group.MapGet("/", async (SurveyStatus? status, ISurveyService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListAsync(status, ct)))
            .Produces<IReadOnlyList<SurveyDto>>()
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/{id:guid}", async (Guid id, ISurveyService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetAsync(id, ct)))
            .Produces<SurveyDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPost("/", async (CreateSurveyBody body, ISurveyService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(body);
                var questions = body.Questions.Select(q => new SurveyQuestionInput(q.Text, q.QuestionType)).ToList();
                var created = await service.CreateAsync(
                    new CreateSurveyInput(body.Title, body.Description, body.OpensOn, body.ClosesOn, questions), ct);
                return Results.Created($"/api/surveys/{created.Id}", created);
            })
            .Produces<SurveyDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PermissionCatalog.SurveysManage);

        group.MapPost("/{id:guid}/open", async (Guid id, ISurveyService service, CancellationToken ct) =>
                TypedResults.Ok(await service.OpenAsync(id, ct)))
            .Produces<SurveyDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.SurveysManage);

        group.MapPost("/{id:guid}/close", async (Guid id, ISurveyService service, CancellationToken ct) =>
                TypedResults.Ok(await service.CloseAsync(id, ct)))
            .Produces<SurveyDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.SurveysManage);

        group.MapPost("/{id:guid}/responses", async (Guid id, SubmitSurveyResponseBody body, ISurveyService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(body);
                var answers = (body.Answers ?? new List<SurveyAnswerBody>())
                    .Select(a => new SurveyAnswerInput(a.QuestionId, a.TextValue, a.RatingValue)).ToList();
                var response = await service.SubmitResponseAsync(id, new SubmitSurveyResponseInput(body.EmployeeId, answers), ct);
                return Results.Created($"/api/surveys/{id}/responses/{response.Id}", response);
            })
            .Produces<SurveyResponseDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/{id:guid}/enps", async (Guid id, ISurveyService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetEnpsAsync(id, ct)))
            .WithSummary("Employee Net Promoter Score computed from the survey's Enps-type question(s)")
            .Produces<SurveyEnpsResult>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.SurveysManage);

        return app;
    }
}
