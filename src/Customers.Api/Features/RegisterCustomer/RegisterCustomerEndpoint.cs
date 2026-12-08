using Customers.Api.Infrastructure.RateLimiting;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Customers.Api.Features.RegisterCustomer;

public static class RegisterCustomerEndpoint
{
    public static IEndpointRouteBuilder MapRegisterCustomer(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/clientes",
                (RegisterCustomerRequest request, RegisterCustomerHandler handler, CancellationToken ct) =>
                    handler.HandleAsync(request, ct))
            .Produces<RegisterCustomerResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .WithMetadata(new RequestSizeLimitAttribute(16 * 1024))
            .RequireRateLimiting(RateLimitPolicies.Register);
        return app;
    }
}
