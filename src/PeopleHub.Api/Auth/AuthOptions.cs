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
}
