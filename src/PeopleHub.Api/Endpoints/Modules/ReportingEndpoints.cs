using System.ComponentModel.DataAnnotations;
using PeopleHub.Api.Auth;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Reporting;

namespace PeopleHub.Api.Endpoints.Modules;

public sealed record ReportFilterBody(
    [property: Required] string Field, [property: Required] string Value);

public sealed record ReportDefinitionBody(
    [property: Required, MaxLength(150)] string Name,
    [property: Required] ReportSourceModule SourceModule,
    [property: Required, MinLength(1)] IReadOnlyList<string> Fields,
    IReadOnlyList<ReportFilterBody>? Filters);

public static class ReportingEndpoints
{
    public static WebApplication MapReportingEndpoints(this WebApplication app)
    {
        RouteGroupBuilder fields = app.MapGroup("/api/reports/fields").WithTags("Reports");

        fields.MapGet("/", (IReportingService service) => TypedResults.Ok(service.GetFieldCatalog()))
            .WithSummary("The allowed fields per report source module, for a field picker UI")
            .Produces<IReadOnlyDictionary<ReportSourceModule, IReadOnlyList<string>>>()
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        RouteGroupBuilder reports = app.MapGroup("/api/reports").WithTags("Reports");

        reports.MapGet("/", async (IReportingService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListAsync(ct)))
            .WithSummary("List saved reports")
            .Produces<IReadOnlyList<ReportDefinitionDto>>()
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        reports.MapGet("/{id:guid}", async (Guid id, IReportingService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetAsync(id, ct)))
            .Produces<ReportDefinitionDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        reports.MapPost("/", async (ReportDefinitionBody body, IReportingService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(body);
                var filters = body.Filters?.Select(f => new ReportFilter(f.Field, f.Value)).ToList();
                ReportDefinitionDto created = await service.CreateAsync(
                    new ReportDefinitionInput(body.Name, body.SourceModule, body.Fields, filters), ct);
                return Results.Created($"/api/reports/{created.Id}", created);
            })
            .WithSummary("Save a report definition (source module, fields, equality filters)")
            .Produces<ReportDefinitionDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        reports.MapDelete("/{id:guid}", async (Guid id, IReportingService service, CancellationToken ct) =>
            {
                await service.DeleteAsync(id, ct);
                return Results.NoContent();
            })
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        reports.MapGet("/{id:guid}/export", async (Guid id, string? format, IReportingService service, CancellationToken ct) =>
            {
                ReportExportFormat parsed = string.Equals(format, "xlsx", StringComparison.OrdinalIgnoreCase)
                    ? ReportExportFormat.Xlsx
                    : string.IsNullOrEmpty(format) || string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase)
                        ? ReportExportFormat.Csv
                        : throw new PeopleHub.Data.Services.PeopleHubDomainException("Query parameter 'format' must be 'csv' or 'xlsx'.");
                ReportExportResult result = await service.ExportAsync(id, parsed, ct);
                return Results.File(result.Content, result.ContentType, result.FileName);
            })
            .WithSummary("Export a saved report; ?format=csv (default) or xlsx")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        return app;
    }
}
