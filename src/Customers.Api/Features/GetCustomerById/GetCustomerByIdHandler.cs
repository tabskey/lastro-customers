using Customers.Api.Domain;

using Microsoft.AspNetCore.Http.HttpResults;

namespace Customers.Api.Features.GetCustomerById;

public sealed class GetCustomerByIdHandler(ICustomerRepository repository)
{
    public async Task<IResult> HandleAsync(Guid id, CancellationToken ct)
    {
        var customer = await repository.GetByIdAsync(id, ct);
        if (customer is null)
        {
            return TypedResults.NotFound();
        }

        return TypedResults.Ok(new CustomerResponse(customer.Id, customer.Name, customer.Cpf.Masked, customer.Email,
            customer.BirthDate, customer.MonthlyIncome));
    }
}
