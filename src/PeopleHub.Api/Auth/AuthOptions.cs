namespace PeopleHub.Api.Auth;

/// <summary>Bound from the "Auth" configuration section.</summary>
public sealed class AuthOptions
{
    public bool Enabled { get; set; }

    /// <summary>HMAC signing key (at least 32 characters). Never commit it; supply via Auth__JwtKey.</summary>
    public string? JwtKey { get; set; }

    public string Issuer { get; set; } = "peoplehub-api";
    public string Audience { get; set; } = "peoplehub-clients";
    public int TokenLifetimeMinutes { get; set; } = 60;

    /// <summary>
    /// Dev-grade credential store: there is no password table, so users are declared in configuration
    /// (Auth:DevUsers:0:Email, :Password, :Role, :EmployeeId). Supply passwords via environment variables
    /// or user-secrets only. Replace with a real identity provider before production use.
    /// </summary>
    public List<DevUser> DevUsers { get; set; } = new();
}

public sealed class DevUser
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string Role { get; set; } = PeopleHubRoles.Employee;
    public Guid? EmployeeId { get; set; }
}
