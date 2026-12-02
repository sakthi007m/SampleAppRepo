using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;

namespace PeopleHub.Api.Endpoints;

/// <summary>Paged list envelope returned by every list endpoint that is paged.</summary>
public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

/// <summary>Validated paging parameters.</summary>
public readonly record struct PageRequest(int Page, int PageSize)
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;

    public int Skip => (Page - 1) * PageSize;

    /// <summary>Applies defaults and rejects page &lt; 1 or pageSize outside 1..MaxPageSize with a 400.</summary>
    public static PageRequest From(int? page, int? pageSize)
    {
        int resolvedPage = page ?? 1;
        int resolvedSize = pageSize ?? DefaultPageSize;
        if (resolvedPage < 1)
        {
            throw new PeopleHubDomainException("Query parameter 'page' must be 1 or greater.");
        }
        if (resolvedSize < 1 || resolvedSize > MaxPageSize)
        {
            throw new PeopleHubDomainException($"Query parameter 'pageSize' must be between 1 and {MaxPageSize}.");
        }
        return new PageRequest(resolvedPage, resolvedSize);
    }
}

internal static class EndpointSupport
{
    /// <summary>Counts and fetches one page. The query must already be ordered.</summary>
    public static async Task<PagedResponse<TOut>> ToPagedAsync<TIn, TOut>(
        IQueryable<TIn> orderedQuery, PageRequest page, Func<TIn, TOut> map, CancellationToken ct)
    {
        int total = await orderedQuery.CountAsync(ct);
        List<TIn> rows = await orderedQuery.Skip(page.Skip).Take(page.PageSize).ToListAsync(ct);
        return new PagedResponse<TOut>(rows.Select(map).ToList(), total, page.Page, page.PageSize);
    }

    /// <summary>Runs DataAnnotations validation on a request DTO and throws a 400 naming every failed rule.</summary>
    public static void Validate(object request)
    {
        var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
        var context = new System.ComponentModel.DataAnnotations.ValidationContext(request);
        if (!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(request, context, results, validateAllProperties: true))
        {
            throw new PeopleHubDomainException("Validation failed: " + string.Join(" ", results.Select(r => r.ErrorMessage)));
        }
    }

    /// <summary>404 if the employee is missing, 409 if not Active.</summary>
    public static async Task RequireActiveEmployeeAsync(PeopleHub.Data.PeopleHubDbContext db, Guid employeeId, CancellationToken ct)
    {
        EmployeeStatus? status = await db.Employees.AsNoTracking()
            .Where(e => e.Id == employeeId)
            .Select(e => (EmployeeStatus?)e.Status)
            .FirstOrDefaultAsync(ct);
        if (status is null)
        {
            throw new EntityNotFoundException(nameof(Employee), employeeId);
        }
        if (status != EmployeeStatus.Active)
        {
            throw new EmployeeNotActiveException(employeeId, status.Value.ToString());
        }
    }

    public static void RequireText(string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new PeopleHubDomainException($"Field '{field}' is required.");
        }
    }

    public static async Task RequireExistsAsync<T>(IQueryable<T> set, Guid id, string entityName, CancellationToken ct)
        where T : Entity
    {
        if (!await set.AnyAsync(e => e.Id == id, ct))
        {
            throw new EntityNotFoundException(entityName, id);
        }
    }

    // ---- ETag / If-Match support for IVersioned entities --------------------------------------------------

    /// <summary>Formats a concurrency token (uint on Postgres, byte[] on SQL Server) as a quoted ETag.</summary>
    public static string FormatETag(object? token) => token switch
    {
        uint version => $"\"{version}\"",
        byte[] rowVersion => $"\"{Convert.ToBase64String(rowVersion)}\"",
        _ => throw new InvalidOperationException("Entity has no readable concurrency token."),
    };

    public static void SetETag(HttpContext http, EntityEntry entry) =>
        http.Response.Headers.ETag = FormatETag(entry.GetVersionToken());

    /// <summary>
    /// Checks the If-Match header against the loaded entity. Returns a problem result (428 when the header is
    /// missing, 412 when stale) or null when the request may proceed. On success the original token is pinned so
    /// the UPDATE also fails if another writer wins the race.
    /// </summary>
    public static IResult? CheckIfMatch(HttpContext http, EntityEntry entry, bool required)
    {
        string? header = http.Request.Headers.IfMatch.ToString();
        if (string.IsNullOrWhiteSpace(header))
        {
            return required
                ? Results.Problem(
                    statusCode: StatusCodes.Status428PreconditionRequired,
                    title: "Precondition required",
                    detail: "This operation requires an If-Match header with the ETag returned by a previous read.")
                : null;
        }

        object? current = entry.GetVersionToken();
        string currentETag = FormatETag(current);
        bool matches = header.Split(',')
            .Select(part => part.Trim())
            .Any(part => part == "*" || StripWeak(part) == currentETag);
        if (!matches)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status412PreconditionFailed,
                title: "Precondition failed",
                detail: "The resource was modified since it was read. Fetch it again and retry with the new ETag.");
        }

        entry.SetOriginalVersionToken(current);
        return null;
    }

    public static IResult ConcurrencyConflict() => Results.Problem(
        statusCode: StatusCodes.Status412PreconditionFailed,
        title: "Precondition failed",
        detail: "The resource was modified by another request. Fetch it again and retry with the new ETag.");

    private static string StripWeak(string etag) => etag.StartsWith("W/", StringComparison.Ordinal) ? etag[2..] : etag;
}
