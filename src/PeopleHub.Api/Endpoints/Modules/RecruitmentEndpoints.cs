using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using PeopleHub.Api.Auth;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Identity;
using PeopleHub.Data.Modules.Recruitment;

namespace PeopleHub.Api.Endpoints.Modules;

public sealed record RecruitmentJobOpeningRequest(
    [property: Required, MaxLength(200)] string Title,
    [property: MaxLength(8000)] string? Description,
    [property: Required] Guid DepartmentId,
    Guid? DesignationId,
    [property: Range(1, 10000)] int Positions = 1);

public sealed record RecruitmentCandidateRequest(
    [property: Required, MaxLength(100)] string FirstName,
    [property: Required, MaxLength(100)] string LastName,
    [property: Required, EmailAddress, MaxLength(320)] string Email,
    [property: MaxLength(30)] string? Phone,
    [property: MaxLength(2000)] string? ResumeUrl);

public sealed record RecruitmentApplyRequest([property: Required] Guid JobOpeningId, [property: Required] Guid CandidateId);

public sealed record RecruitmentAdvanceRequest([property: Required] ApplicationStatus Status);

public sealed record RecruitmentAcceptOfferRequest(Guid? DesignationId, Guid? ManagerId, DateOnly? HireDate, [property: MaxLength(30)] string? EmployeeCode);

public sealed record RecruitmentScheduleInterviewRequest(
    [property: Required] Guid JobApplicationId,
    [property: Required] Guid InterviewerId,
    [property: Required] DateTimeOffset ScheduledAt,
    [property: Range(5, 480)] int? DurationMinutes = null);

public sealed record RecruitmentOfferRequest(
    [property: Required] Guid JobApplicationId,
    [property: Range(0, 1000000000)] decimal Salary,
    [property: Required, StringLength(3, MinimumLength = 3)] string Currency,
    DateOnly StartDate,
    DateOnly ExpiresOn);

public sealed record RecruitmentDocumentRequest(
    [property: Required, MaxLength(50)] string DocumentType,
    [property: Required, MaxLength(260)] string FileName,
    [property: Required, MaxLength(500)] string StorageReference,
    [property: MaxLength(100)] string? ContentType,
    [property: Range(0, long.MaxValue)] long? SizeBytes);

public sealed record RecruitmentCompleteInterviewRequest([property: Range(0, 10)] int Score, [property: MaxLength(4000)] string? Feedback);

public static class RecruitmentEndpoints
{
    public static IEndpointRouteBuilder MapRecruitmentEndpoints(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/recruitment").WithTags("Recruitment");
        MapOpenings(group.MapGroup("/job-openings"));
        MapCandidates(group.MapGroup("/candidates"));
        MapApplications(group.MapGroup("/applications"));
        MapInterviews(group.MapGroup("/interviews"));
        MapOffers(group.MapGroup("/offers"));
        MapOnboarding(group.MapGroup("/onboarding"));
        MapDocuments(group);
        return routes;
    }

    private static PagedResponse<T> ToResponse<T>(PeopleHub.Data.Services.PagedResult<T> result) =>
        new(result.Items, result.TotalCount, result.Page, result.PageSize);

    private static void MapOpenings(RouteGroupBuilder g)
    {
        g.MapPost("/", async (RecruitmentJobOpeningRequest r, IJobOpeningService svc, CancellationToken ct) =>
            {
                EndpointSupport.Validate(r);
                JobOpeningView view = await svc.CreateAsync(new JobOpeningInput(r.Title, r.Description, r.DepartmentId, r.DesignationId, r.Positions), ct);
                return Results.Created($"/api/recruitment/job-openings/{view.Id}", view);
            })
            .WithSummary("Create a Draft job opening")
            .Produces<JobOpeningView>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapGet("/", async (JobOpeningStatus? status, Guid? departmentId, string? search, int? page, int? pageSize,
                IJobOpeningService svc, CancellationToken ct) =>
            {
                PageRequest p = PageRequest.From(page, pageSize);
                return Results.Ok(ToResponse(await svc.ListAsync(new JobOpeningFilter(status, departmentId, search), p.Page, p.PageSize, ct)));
            })
            .WithSummary("List job openings (filter: status, departmentId, search; paged)")
            .Produces<PagedResponse<JobOpeningView>>()
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        g.MapGet("/{id:guid}", async (Guid id, IJobOpeningService svc, CancellationToken ct) => Results.Ok(await svc.GetAsync(id, ct)))
            .WithSummary("Get a job opening")
            .Produces<JobOpeningView>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        g.MapPut("/{id:guid}", async (Guid id, RecruitmentJobOpeningRequest r, IJobOpeningService svc, CancellationToken ct) =>
            {
                EndpointSupport.Validate(r);
                return Results.Ok(await svc.UpdateAsync(id, new JobOpeningInput(r.Title, r.Description, r.DepartmentId, r.DesignationId, r.Positions), ct));
            })
            .WithSummary("Update a Draft or Open job opening")
            .Produces<JobOpeningView>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapPost("/{id:guid}/open", async (Guid id, IJobOpeningService svc, CancellationToken ct) => Results.Ok(await svc.OpenAsync(id, ct)))
            .WithSummary("Open a Draft job opening")
            .Produces<JobOpeningView>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapPost("/{id:guid}/close", async (Guid id, IJobOpeningService svc, CancellationToken ct) => Results.Ok(await svc.CloseAsync(id, ct)))
            .WithSummary("Close an Open job opening")
            .Produces<JobOpeningView>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapDelete("/{id:guid}", async (Guid id, IJobOpeningService svc, CancellationToken ct) =>
            {
                await svc.DeleteAsync(id, ct);
                return Results.NoContent();
            })
            .WithSummary("Delete a Draft job opening that has no applications")
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);
    }

    private static void MapCandidates(RouteGroupBuilder g)
    {
        g.MapPost("/", async (RecruitmentCandidateRequest r, ICandidateService svc, CancellationToken ct) =>
            {
                EndpointSupport.Validate(r);
                CandidateView view = await svc.CreateAsync(new CandidateInput(r.FirstName, r.LastName, r.Email, r.Phone, r.ResumeUrl), ct);
                return Results.Created($"/api/recruitment/candidates/{view.Id}", view);
            })
            .WithSummary("Create a candidate (email unique, case-insensitive)")
            .Produces<CandidateView>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapGet("/", async (string? search, int? page, int? pageSize, ICandidateService svc, CancellationToken ct) =>
            {
                PageRequest p = PageRequest.From(page, pageSize);
                return Results.Ok(ToResponse(await svc.ListAsync(search, p.Page, p.PageSize, ct)));
            })
            .WithSummary("List candidates (search by name or email; paged)")
            .Produces<PagedResponse<CandidateView>>()
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapGet("/{id:guid}", async (Guid id, ICandidateService svc, CancellationToken ct) => Results.Ok(await svc.GetAsync(id, ct)))
            .WithSummary("Get a candidate")
            .Produces<CandidateView>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapPut("/{id:guid}", async (Guid id, RecruitmentCandidateRequest r, ICandidateService svc, CancellationToken ct) =>
            {
                EndpointSupport.Validate(r);
                return Results.Ok(await svc.UpdateAsync(id, new CandidateInput(r.FirstName, r.LastName, r.Email, r.Phone, r.ResumeUrl), ct));
            })
            .WithSummary("Update a candidate")
            .Produces<CandidateView>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapDelete("/{id:guid}", async (Guid id, ICandidateService svc, CancellationToken ct) =>
            {
                await svc.DeleteAsync(id, ct);
                return Results.NoContent();
            })
            .WithSummary("Delete a candidate that has no applications")
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);
    }

    private static void MapApplications(RouteGroupBuilder g)
    {
        g.MapPost("/", async (RecruitmentApplyRequest r, IApplicationService svc, CancellationToken ct) =>
            {
                EndpointSupport.Validate(r);
                ApplicationView view = await svc.ApplyAsync(r.JobOpeningId, r.CandidateId, ct);
                return Results.Created($"/api/recruitment/applications/{view.Id}", view);
            })
            .WithSummary("Create an Applied application for an Open job opening")
            .Produces<ApplicationView>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapGet("/", async (Guid? jobOpeningId, Guid? candidateId, ApplicationStatus? status, int? page, int? pageSize,
                IApplicationService svc, CancellationToken ct) =>
            {
                PageRequest p = PageRequest.From(page, pageSize);
                return Results.Ok(ToResponse(await svc.ListAsync(new ApplicationFilter(jobOpeningId, candidateId, status), p.Page, p.PageSize, ct)));
            })
            .WithSummary("List applications (filter: jobOpeningId, candidateId, status; paged)")
            .Produces<PagedResponse<ApplicationView>>()
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapGet("/{id:guid}", async (Guid id, IApplicationService svc, CancellationToken ct) => Results.Ok(await svc.GetAsync(id, ct)))
            .WithSummary("Get an application")
            .Produces<ApplicationView>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapPost("/{id:guid}/advance", async (Guid id, RecruitmentAdvanceRequest r, IApplicationService svc, CancellationToken ct) =>
                Results.Ok(await svc.AdvanceAsync(id, r.Status, ct)))
            .WithSummary("Move an application to the next stage (Screening, Interviewing, Offered) or Rejected")
            .Produces<ApplicationView>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapPost("/{id:guid}/reject", async (Guid id, IApplicationService svc, CancellationToken ct) =>
                Results.Ok(await svc.AdvanceAsync(id, ApplicationStatus.Rejected, ct)))
            .WithSummary("Reject an application (also cancels its scheduled interviews)")
            .Produces<ApplicationView>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapPost("/{id:guid}/withdraw", async (Guid id, IApplicationService svc, CancellationToken ct) =>
                Results.Ok(await svc.WithdrawAsync(id, ct)))
            .WithSummary("Withdraw an application (also cancels its scheduled interviews and open offers)")
            .Produces<ApplicationView>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapPost("/{id:guid}/accept-offer", async (Guid id, RecruitmentAcceptOfferRequest? r, IApplicationService svc, CancellationToken ct) =>
            {
                if (r is not null) EndpointSupport.Validate(r);
                OfferAcceptanceResult result = await svc.AcceptOfferAsync(
                    id, new AcceptOfferInput(r?.DesignationId, r?.ManagerId, r?.HireDate, r?.EmployeeCode), ct);
                return result.Created
                    ? Results.Created($"/api/employees/{result.Employee.Id}", result)
                    : Results.Ok(result);
            })
            .WithSummary("Accept the offer: application becomes Hired, the candidate becomes an Active employee and an onboarding checklist is created (works without an offer row; idempotent, 200 when already converted)")
            .Produces<OfferAcceptanceResult>(StatusCodes.Status201Created)
            .Produces<OfferAcceptanceResult>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);
    }

    private static void MapInterviews(RouteGroupBuilder g)
    {
        g.MapPost("/", async (RecruitmentScheduleInterviewRequest r, IInterviewService svc, CancellationToken ct) =>
            {
                EndpointSupport.Validate(r);
                InterviewView view = await svc.ScheduleAsync(r.JobApplicationId, r.InterviewerId, r.ScheduledAt, r.DurationMinutes, ct);
                return Results.Created($"/api/recruitment/interviews/{view.Id}", view);
            })
            .WithSummary("Schedule an interview (future time; interviewer must be Active and free for durationMinutes, default 60)")
            .Produces<InterviewView>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapGet("/", async (Guid? jobApplicationId, Guid? interviewerId, InterviewStatus? status, DateTimeOffset? from, DateTimeOffset? to,
                int? page, int? pageSize, IInterviewService svc, CancellationToken ct) =>
            {
                PageRequest p = PageRequest.From(page, pageSize);
                return Results.Ok(ToResponse(await svc.ListAsync(
                    new InterviewFilter(jobApplicationId, interviewerId, status, from?.ToUniversalTime(), to?.ToUniversalTime()), p.Page, p.PageSize, ct)));
            })
            .WithSummary("List interviews (filter: jobApplicationId, interviewerId, status, from, to; paged)")
            .Produces<PagedResponse<InterviewView>>()
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapGet("/{id:guid}", async (Guid id, IInterviewService svc, CancellationToken ct) => Results.Ok(await svc.GetAsync(id, ct)))
            .WithSummary("Get an interview")
            .Produces<InterviewView>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapPost("/{id:guid}/complete", async (Guid id, RecruitmentCompleteInterviewRequest r, IInterviewService svc, CancellationToken ct) =>
            {
                EndpointSupport.Validate(r);
                return Results.Ok(await svc.CompleteAsync(id, r.Score, r.Feedback, ct));
            })
            .WithSummary("Complete a Scheduled interview with a 0-10 score")
            .Produces<InterviewView>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapPost("/{id:guid}/cancel", async (Guid id, IInterviewService svc, CancellationToken ct) => Results.Ok(await svc.CancelAsync(id, ct)))
            .WithSummary("Cancel a Scheduled interview")
            .Produces<InterviewView>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);
    }

    private static void MapOffers(RouteGroupBuilder g)
    {
        g.MapPost("/", async (RecruitmentOfferRequest r, IOfferService svc, CancellationToken ct) =>
            {
                EndpointSupport.Validate(r);
                OfferView view = await svc.CreateAsync(new OfferInput(r.JobApplicationId, r.Salary, r.Currency, r.StartDate, r.ExpiresOn), ct);
                return Results.Created($"/api/recruitment/offers/{view.Id}", view);
            })
            .WithSummary("Create a Draft offer for an Interviewing/Offered application")
            .Produces<OfferView>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapGet("/", async (Guid? jobApplicationId, OfferStatus? status, int? page, int? pageSize, IOfferService svc, CancellationToken ct) =>
            {
                PageRequest p = PageRequest.From(page, pageSize);
                return Results.Ok(ToResponse(await svc.ListAsync(new OfferFilter(jobApplicationId, status), p.Page, p.PageSize, ct)));
            })
            .WithSummary("List offers (filter: jobApplicationId, status; paged)")
            .Produces<PagedResponse<OfferView>>()
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapGet("/{id:guid}", async (Guid id, IOfferService svc, CancellationToken ct) => Results.Ok(await svc.GetAsync(id, ct)))
            .WithSummary("Get an offer")
            .Produces<OfferView>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapPost("/{id:guid}/extend", async (Guid id, IOfferService svc, CancellationToken ct) => Results.Ok(await svc.ExtendAsync(id, ct)))
            .WithSummary("Extend a Draft offer to the candidate (application becomes Offered)")
            .Produces<OfferView>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapPost("/{id:guid}/accept", async (Guid id, RecruitmentAcceptOfferRequest? r, IOfferService svc, CancellationToken ct) =>
            {
                if (r is not null) EndpointSupport.Validate(r);
                OfferAcceptanceResult result = await svc.AcceptAsync(
                    id, new AcceptOfferInput(r?.DesignationId, r?.ManagerId, r?.HireDate, r?.EmployeeCode), ct);
                return result.Created
                    ? Results.Created($"/api/employees/{result.Employee.Id}", result)
                    : Results.Ok(result);
            })
            .WithSummary("Accept an Extended offer and convert the candidate to an employee (hire date defaults to the offer start date)")
            .Produces<OfferAcceptanceResult>(StatusCodes.Status201Created)
            .Produces<OfferAcceptanceResult>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapPost("/{id:guid}/decline", async (Guid id, IOfferService svc, CancellationToken ct) => Results.Ok(await svc.DeclineAsync(id, ct)))
            .WithSummary("Candidate declines an Extended offer (application becomes Withdrawn)")
            .Produces<OfferView>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapPost("/{id:guid}/expire", async (Guid id, IOfferService svc, CancellationToken ct) => Results.Ok(await svc.ExpireAsync(id, ct)))
            .WithSummary("Mark an offer Expired (only after its expiry date)")
            .Produces<OfferView>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapPost("/{id:guid}/withdraw", async (Guid id, IOfferService svc, CancellationToken ct) => Results.Ok(await svc.WithdrawAsync(id, ct)))
            .WithSummary("Employer withdraws a Draft/Extended offer")
            .Produces<OfferView>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);
    }

    private static void MapOnboarding(RouteGroupBuilder g)
    {
        g.MapGet("/employees/{employeeId:guid}", async (Guid employeeId, IOnboardingService svc, CancellationToken ct) =>
                Results.Ok(await svc.ListChecklistsAsync(employeeId, ct)))
            .WithSummary("Onboarding checklists with tasks for an employee")
            .Produces<IReadOnlyList<OnboardingChecklistView>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapGet("/tasks", async (Guid? employeeId, Guid? assigneeId, OnboardingTaskStatus? status, bool? overdue,
                int? page, int? pageSize, IOnboardingService svc, CancellationToken ct) =>
            {
                PageRequest p = PageRequest.From(page, pageSize);
                return Results.Ok(ToResponse(await svc.ListTasksAsync(
                    new OnboardingTaskFilter(employeeId, assigneeId, status, overdue == true), p.Page, p.PageSize, ct)));
            })
            .WithSummary("List onboarding tasks (filter: employeeId, assigneeId, status, overdue; paged)")
            .Produces<PagedResponse<OnboardingTaskView>>()
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapPost("/tasks/{id:guid}/complete", async (Guid id, IOnboardingService svc, CancellationToken ct) => Results.Ok(await svc.CompleteTaskAsync(id, ct)))
            .WithSummary("Complete a Pending onboarding task")
            .Produces<OnboardingTaskView>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapPost("/tasks/{id:guid}/skip", async (Guid id, IOnboardingService svc, CancellationToken ct) => Results.Ok(await svc.SkipTaskAsync(id, ct)))
            .WithSummary("Skip a Pending onboarding task")
            .Produces<OnboardingTaskView>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);
    }

    private static Guid? ActorEmployeeId(ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirst("employee_id")?.Value, out Guid id) ? id : null;

    private static DocumentInput ToInput(RecruitmentDocumentRequest r, ClaimsPrincipal user) =>
        new(r.DocumentType, r.FileName, r.StorageReference, r.ContentType, r.SizeBytes, ActorEmployeeId(user));

    // Documents are metadata and reference only; no file is stored by the API.
    private static void MapDocuments(RouteGroupBuilder g)
    {
        g.MapPost("/candidates/{candidateId:guid}/documents", async (
                Guid candidateId, RecruitmentDocumentRequest r, ClaimsPrincipal user, IDocumentService svc, CancellationToken ct) =>
            {
                EndpointSupport.Validate(r);
                DocumentView view = await svc.AddForCandidateAsync(candidateId, ToInput(r, user), ct);
                return Results.Created($"/api/recruitment/candidates/{candidateId}/documents", view);
            })
            .WithSummary("Attach document metadata to a candidate")
            .Produces<DocumentView>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapGet("/candidates/{candidateId:guid}/documents", async (Guid candidateId, IDocumentService svc, CancellationToken ct) =>
                Results.Ok(await svc.ListForCandidateAsync(candidateId, ct)))
            .WithSummary("List a candidate's documents")
            .Produces<IReadOnlyList<DocumentView>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapPost("/employees/{employeeId:guid}/documents", async (
                Guid employeeId, RecruitmentDocumentRequest r, ClaimsPrincipal user, IDocumentService svc, CancellationToken ct) =>
            {
                EndpointSupport.Validate(r);
                DocumentView view = await svc.AddForEmployeeAsync(employeeId, ToInput(r, user), ct);
                return Results.Created($"/api/recruitment/employees/{employeeId}/documents", view);
            })
            .WithSummary("Attach document metadata to an employee")
            .Produces<DocumentView>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapGet("/employees/{employeeId:guid}/documents", async (Guid employeeId, IDocumentService svc, CancellationToken ct) =>
                Results.Ok(await svc.ListForEmployeeAsync(employeeId, ct)))
            .WithSummary("List an employee's documents")
            .Produces<IReadOnlyList<DocumentView>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);

        g.MapDelete("/documents/{id:guid}", async (Guid id, IDocumentService svc, CancellationToken ct) =>
            {
                await svc.DeleteAsync(id, ct);
                return Results.NoContent();
            })
            .WithSummary("Delete document metadata")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.RecruitmentManage);
    }
}
