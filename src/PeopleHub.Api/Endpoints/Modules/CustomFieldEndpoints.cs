using System.ComponentModel.DataAnnotations;
using PeopleHub.Api.Auth;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.CustomFields;

namespace PeopleHub.Api.Endpoints.Modules;

public sealed record CustomFieldDefinitionBody(
    [property: Required] CustomFieldEntityType EntityType,
    [property: Required, MaxLength(100)] string Name,
    [property: Required] CustomFieldDataType DataType,
    bool IsRequired = false);

public sealed record CustomFieldValueBody([property: MaxLength(2000)] string? Value);

public static class CustomFieldEndpoints
{
    public static WebApplication MapCustomFieldEndpoints(this WebApplication app)
    {
        RouteGroupBuilder definitions = app.MapGroup("/api/custom-fields").WithTags("CustomFields");

        definitions.MapGet("/", async (CustomFieldEntityType? entityType, ICustomFieldService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListDefinitionsAsync(entityType, ct)))
            .WithSummary("List custom field definitions, optionally for one entity type")
            .Produces<IReadOnlyList<CustomFieldDefinitionDto>>()
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        definitions.MapPost("/", async (CustomFieldDefinitionBody body, ICustomFieldService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(body);
                CustomFieldDefinitionDto created = await service.DefineAsync(
                    new CustomFieldDefinitionInput(body.EntityType, body.Name, body.DataType, body.IsRequired), ct);
                return Results.Created($"/api/custom-fields/{created.Id}", created);
            })
            .WithSummary("Define a custom field on Employee, Project or Asset")
            .Produces<CustomFieldDefinitionDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.AdminOnly);

        definitions.MapDelete("/{id:guid}", async (Guid id, ICustomFieldService service, CancellationToken ct) =>
            {
                await service.DeleteDefinitionAsync(id, ct);
                return Results.NoContent();
            })
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.AdminOnly);

        RouteGroupBuilder values = app.MapGroup("/api/custom-fields/{entityType}/{entityId:guid}/values").WithTags("CustomFields");

        values.MapGet("/", async (CustomFieldEntityType entityType, Guid entityId, ICustomFieldService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetValuesAsync(entityType, entityId, ct)))
            .WithSummary("Get every custom field's value for one record (missing values are null)")
            .Produces<IReadOnlyList<CustomFieldValueDto>>()
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        values.MapPut("/{fieldId:guid}", async (
                Guid entityId, Guid fieldId, CustomFieldValueBody body, ICustomFieldService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(body);
                await service.SetValueAsync(fieldId, entityId, body.Value, ct);
                return Results.NoContent();
            })
            .WithSummary("Set one custom field's value on one record")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        return app;
    }
}
