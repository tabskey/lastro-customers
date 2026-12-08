using Customers.Api.Features.SeedDemoCustomers;

namespace Customers.Api.Infrastructure.Seed;

public sealed class DemoSeedHostedService(
    IServiceScopeFactory scopes, IConfiguration config, ILogger<DemoSeedHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // shortcut: the seed runs once at startup with no retry; add retry if the compose stops guaranteeing the migrator runs first.
        if (!config.GetValue("Seed:Enabled", false)) return;

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<DemoCustomersSeeder>().SeedAsync(stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Only the type name: messages may carry personal data. A seed failure must not take the API down.
            logger.LogError("Demo seed failed: {ExceptionType}", ex.GetType().Name);
        }
    }
}
