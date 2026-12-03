using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;

namespace PeopleHub.Api;

/// <summary>Maps domain and database exceptions to RFC 7807 problem details. Raw DB errors are logged, never returned.</summary>
public sealed class ApiExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetails;
    private readonly ILogger<ApiExceptionHandler> _logger;

    public ApiExceptionHandler(IProblemDetailsService problemDetails, ILogger<ApiExceptionHandler> logger)
    {
        _problemDetails = problemDetails;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            return true; // client went away; nothing to write
        }

        (int status, string title, string detail) = Map(exception);
        if (status >= 500)
        {
            _logger.LogError(exception, "Unhandled exception on {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            _logger.LogInformation("Request rejected ({Status}) on {Method} {Path}: {ExceptionType}",
                status, httpContext.Request.Method, httpContext.Request.Path, exception.GetType().Name);
        }

        httpContext.Response.StatusCode = status;
        return await _problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = null, // keeps exception details out of the response in every environment
            ProblemDetails = new ProblemDetails { Status = status, Title = title, Detail = detail },
        });
    }

    private static (int Status, string Title, string Detail) Map(Exception exception) => exception switch
    {
        EntityNotFoundException e => (404, "Resource not found", e.Message),
        InvalidTimesheetException e => (400, "Invalid timesheet request", e.Message),
        ProjectAssignmentRequiredException e => (422, "Project assignment required", e.Message),
        DailyHoursExceededException e => (422, "Daily hours exceeded", e.Message),
        InsufficientLeaveBalanceException e => (422, "Insufficient leave balance", e.Message),
        InvalidStateTransitionException e => (409, "Invalid state transition", e.Message),
        EmployeeNotActiveException e => (409, "Employee is not active", e.Message),
        SelfApprovalNotAllowedException e => (409, "Self approval not allowed", e.Message),
        DuplicatePayrollRunException e => (409, "Duplicate payroll run", e.Message),
        AssetAlreadyAssignedException e => (409, "Asset already assigned", e.Message),
        DuplicateTenantSlugException e => (409, "Duplicate tenant slug", e.Message),
        DuplicateUserEmailException e => (409, "Duplicate user email", e.Message),
        SystemRoleImmutableException e => (400, "System role is immutable", e.Message),
        RoleInUseException e => (409, "Role in use", e.Message),
        ConcurrencyRetryExhaustedException e => (409, "Concurrent update conflict", e.Message + " Please retry."),
        PeopleHubDomainException e => (400, "Business rule violation", e.Message),
        UnauthorizedAccessException => (403, "Forbidden", "You do not have permission to perform this action."),
        BadHttpRequestException => (400, "Malformed request", "The request body or parameters could not be read."),
        _ => MapDatabase(exception),
    };

    private static (int Status, string Title, string Detail) MapDatabase(Exception exception) =>
        DbErrorClassifier.Classify(exception) switch
        {
            DbErrorKind.UniqueViolation => (409, "Duplicate value", "A record with the same unique value already exists."),
            DbErrorKind.ForeignKeyViolation or DbErrorKind.ForeignKeyOrCheckViolation =>
                (409, "Related record conflict", "The request references a record that does not exist or is still in use."),
            DbErrorKind.CheckViolation => (400, "Invalid value", "A supplied value violates a data constraint."),
            DbErrorKind.Retryable => (409, "Concurrent update conflict", "The operation conflicted with another update. Please retry."),
            _ => (500, "Internal server error", "An unexpected error occurred."),
        };
}
