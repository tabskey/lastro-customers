namespace Customers.Api.Infrastructure.Security;

public sealed class PasswordBreachCheckOptions
{
    public bool Enabled { get; set; } = true;

    public int TimeoutSeconds { get; set; } = 2;
}
