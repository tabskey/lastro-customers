namespace Customers.Api.Infrastructure.Security;

public class JwtOptions
{
    public string? PrivateKeyPath { get; set; }

    public string Issuer { get; set; } = "lastro-customers";

    public string Audience { get; set; } = "lastro";

    public int LifetimeMinutes { get; set; } = 15;

    public int RefreshTokenLifetimeHours { get; set; } = 24;
}
