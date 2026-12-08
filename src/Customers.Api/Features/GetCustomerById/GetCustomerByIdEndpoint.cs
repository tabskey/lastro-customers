using Customers.Api.Infrastructure.Security;

namespace Customers.Api.Features.GetCustomerById;

public static class GetCustomerByIdEndpoint
{
    public static IEndpointRouteBuilder MapGetCustomerById(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/clientes/{id:guid}",
                (Guid id, GetCustomerByIdHandler handler, CancellationToken ct) => handler.HandleAsync(id, ct))
            .WithName("GetCustomerById")
            .Produces<CustomerResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound)
            .RequireOwner("id");
        return app;
    }
}
