using Customers.Api.Features.RegisterCustomer;

using Microsoft.AspNetCore.Http.HttpResults;

namespace Customers.Api.Features.SeedDemoCustomers;

public sealed class DemoCustomersSeeder(RegisterCustomerHandler handler, ILogger<DemoCustomersSeeder> logger)
{
    public async Task SeedAsync(CancellationToken ct)
    {
        foreach (var demo in DemoCustomers.All)
        {
            var result = await handler.HandleAsync(demo.Request, ct);
            switch (result)
            {
                case Created<RegisterCustomerResponse> created:
                    logger.LogInformation("Seed: created {Profile} demo customer {CustomerId}",
                        demo.Profile, created.Value!.Id);
                    break;
                case ProblemHttpResult { StatusCode: 409 }:
                    logger.LogInformation("Seed: {Profile} demo customer already exists, skipping", demo.Profile);
                    break;
                default:
                    throw new InvalidOperationException($"Seed data for profile '{demo.Profile}' was rejected.");
            }
        }
    }
}
