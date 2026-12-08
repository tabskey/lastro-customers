using Customers.Api.Features.RegisterCustomer;

namespace Customers.Api.Features.SeedDemoCustomers;

public sealed record DemoCustomer(string Profile, RegisterCustomerRequest Request);

public static class DemoCustomers
{
    // CPFs match Bureau:DemoScores in lastro-proposals (80, 350, 820).
    public static readonly IReadOnlyList<DemoCustomer> All =
    [
        new("negado", new("Cliente Negado", "00000008095", "negado@lastro.dev",
            new DateOnly(1990, 1, 1), 2000m, "demo-password-negado-123")),
        new("basico", new("Cliente Basico", "00000035068", "basico@lastro.dev",
            new DateOnly(1990, 1, 1), 5000m, "demo-password-basico-123")),
        new("premium", new("Cliente Premium", "00000082066", "premium@lastro.dev",
            new DateOnly(1990, 1, 1), 20000m, "demo-password-premium-123")),
    ];
}
