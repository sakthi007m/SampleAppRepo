using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PeopleHub.Data.Entities;
using Xunit;

namespace PeopleHub.IntegrationTests;

/// <summary>
/// WebApplicationFactory that also serves the app on a loopback Kestrel port. The in-memory TestServer shipped
/// with the net8 test packages cannot write JSON responses when the tests run on a newer shared runtime
/// (PipeWriter.UnflushedBytes), so requests go through real HTTP instead.
/// </summary>
internal sealed class KestrelApiFactory : WebApplicationFactory<Program>
{
    private IHost? _kestrelHost;

    public Uri BaseAddress { get; private set; } = null!;

    protected override IHost CreateHost(IHostBuilder builder)
    {
        IHost testHost = builder.Build(); // keeps the base factory contract (TestServer) satisfied
        builder.ConfigureWebHost(web => web.UseKestrel(options => options.Listen(IPAddress.Loopback, 0)));
        _kestrelHost = builder.Build();
        _kestrelHost.Start();
        string address = _kestrelHost.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        BaseAddress = new Uri(address);
        return testHost;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _kestrelHost?.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>Hosts the real API (Auth disabled) against the shared test database.</summary>
public abstract class ApiTestBase : DatabaseTestBase
{
    private static readonly object FactoryLock = new();
    private static KestrelApiFactory? _factory;
    private static HttpClient? _client;

    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    protected ApiTestBase(DatabaseFixture fixture) : base(fixture)
    {
        Data = new TestData(fixture);
        Client = CreateClient(fixture);
    }

    protected TestData Data { get; }

    protected HttpClient Client { get; }

    private static HttpClient CreateClient(DatabaseFixture fixture)
    {
        lock (FactoryLock)
        {
            if (_client is not null)
            {
                return _client;
            }
            var factory = new KestrelApiFactory();
            factory.WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("ConnectionStrings:PeopleHub", fixture.ConnectionString);
                builder.UseSetting("Database:Provider", fixture.IsSqlServer ? "SqlServer" : "Postgres");
                builder.UseSetting("Auth:Enabled", "false");
            }).CreateClient();
            _factory = factory;
            _client = new HttpClient { BaseAddress = factory.BaseAddress };
            return _client;
        }
    }

    protected static StringContent Body(object payload) =>
        new(JsonSerializer.Serialize(payload, Json), System.Text.Encoding.UTF8, "application/json");

    protected static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        string text = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<T>(text, Json)
            ?? throw new InvalidOperationException("Empty response body: " + text);
    }

    protected async Task<T> GetOkAsync<T>(string url)
    {
        HttpResponseMessage response = await Client.GetAsync(url);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<T>(response);
    }

    protected async Task<T> PostAsync<T>(string url, object? payload, HttpStatusCode expected)
    {
        HttpResponseMessage response = await Client.PostAsync(url, payload is null ? null : Body(payload));
        response.StatusCode.Should().Be(expected, await response.Content.ReadAsStringAsync());
        return await ReadAsync<T>(response);
    }

    protected static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        string text = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(status, text);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json", text);
        using JsonDocument doc = JsonDocument.Parse(text);
        doc.RootElement.GetProperty("status").GetInt32().Should().Be((int)status);
        doc.RootElement.TryGetProperty("title", out _).Should().BeTrue(text);
    }

    protected sealed record Page<T>(List<T> Items, int Total, [property: JsonPropertyName("page")] int PageNumber, int PageSize);

    protected sealed record EmployeeDto(
        Guid Id, string Code, string FirstName, string LastName, string Email, EmployeeStatus Status,
        Guid DepartmentId, Guid DesignationId, Guid? ManagerId, string? Phone, DateOnly? TerminationDate, string? Version);

    protected sealed record NamedDto(Guid Id, string? Name, string? Title);

    protected sealed record ProjectDto(Guid Id, string Code, string Name, ProjectStatus Status, Guid ManagerId, decimal Budget);

    protected sealed record AssignmentDto(Guid Id, Guid ProjectId, Guid EmployeeId);

    protected sealed record TimesheetListDto(Guid Id, Guid EmployeeId, DateOnly WeekStartDate, TimesheetStatus Status, decimal TotalHours);

    protected sealed record LeaveRequestDto(
        Guid Id, Guid EmployeeId, decimal Days, LeaveRequestStatus Status, Guid? ReviewedById, Guid? CancelledById);

    protected sealed record LeaveBalanceDto(Guid LeaveTypeId, int Year, decimal Balance, decimal Used);

    protected sealed record PayrollRunDto(Guid Id, DateOnly PeriodStart, PayrollRunStatus Status, decimal TotalGross, decimal TotalNet, int PayslipCount);

    protected sealed record PayslipDto(Guid Id, Guid EmployeeId, decimal Gross, decimal Net);

    protected sealed record AssetDto(Guid Id, string Tag, AssetStatus Status, string? Version);

    protected sealed record AssetAssignmentDto(Guid Id, Guid AssetId, Guid EmployeeId, DateTimeOffset? ReturnedAt);

    protected sealed record AuditLogDto(Guid Id, Guid? ActorId, string EntityName, string EntityId, string Action);

    protected object NewEmployeePayload(Guid departmentId, Guid designationId, string? email = null, string? code = null) => new
    {
        code = code ?? "C" + Guid.NewGuid().ToString("N")[..8],
        firstName = "Ada",
        lastName = "Lovelace",
        email = email ?? $"ada-{Guid.NewGuid():N}@example.test",
        hireDate = "2024-01-15",
        departmentId,
        designationId,
    };
}
