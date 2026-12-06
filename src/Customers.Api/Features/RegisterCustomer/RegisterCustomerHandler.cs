using System.Diagnostics;

using Customers.Api.Domain;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;

namespace Customers.Api.Features.RegisterCustomer;

public sealed class RegisterCustomerHandler(
    ICustomerRepository repository, IPasswordHasher<Customer> hasher, TimeProvider time)
{
    public async Task<IResult> HandleAsync(RegisterCustomerRequest request, CancellationToken ct)
    {
        var errors = RegisterCustomerValidator.Validate(request);
        if (errors.Count > 0) return TypedResults.ValidationProblem(errors);

        Cpf.TryCreate(request.Cpf, out var cpf);
        // PasswordHasher ignores the user, and the Customer needs the hash before it exists.
        var hash = hasher.HashPassword(null!, request.Password!);

        var created = Customer.Create(request.Name, cpf!, request.Email, request.BirthDate!.Value,
            request.MonthlyIncome!.Value, hash, time);
        if (!created.IsSuccess)
        {
            return TypedResults.ValidationProblem(created.Errors
                .Select(e => e switch
                {
                    CustomerError.Underage => ("birthDate", "É necessário ter 18 anos ou mais."),
                    CustomerError.NegativeIncome => ("monthlyIncome", "Renda mensal não pode ser negativa."),
                    _ => throw new UnreachableException(),
                })
                .GroupBy(e => e.Item1, e => e.Item2)
                .ToDictionary(g => g.Key, g => g.ToArray()));
        }

        var customer = created.Value!;
        if (await repository.ExistsAsync(customer.Cpf, customer.Email, ct)
            || !await repository.AddAsync(customer, ct))
        {
            return TypedResults.Problem(statusCode: 409, title: "CPF ou e-mail já cadastrado.");
        }

        return TypedResults.Created($"/api/v1/clientes/{customer.Id}", new RegisterCustomerResponse(customer.Id));
    }
}
