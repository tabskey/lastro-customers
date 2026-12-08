using System.Diagnostics;

using Customers.Api.Domain;

using Customers.Api.Infrastructure.Security;

using Lastro.Contracts;

using MassTransit;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;

namespace Customers.Api.Features.RegisterCustomer;

public sealed class RegisterCustomerHandler(
    ICustomerRepository repository, IPasswordHasher<Customer> hasher, TimeProvider time,
    IPublishEndpoint publisher, IBreachedPasswordChecker breachedPasswords)
{
    public async Task<IResult> HandleAsync(RegisterCustomerRequest request, CancellationToken ct)
    {
        var errors = RegisterCustomerValidator.Validate(request);
        if (errors.Count > 0) return TypedResults.ValidationProblem(errors);

        var password = PasswordHashing.Normalize(request.Password!);
        if (await breachedPasswords.IsBreachedAsync(password, ct))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["password"] = ["Esta senha apareceu em vazamentos de dados. Escolha outra."],
            });
        }

        Cpf.TryCreate(request.Cpf, out var cpf);
        // PasswordHasher ignores the user, and the Customer needs the hash before it exists.
        // The T-203 login must normalize the password the same way (NFC) before verifying.
        var hash = hasher.HashPassword(null!, password);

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
        if (await repository.ExistsAsync(customer.Cpf, customer.Email, ct))
        {
            return TypedResults.Problem(statusCode: 409, title: "CPF ou e-mail já cadastrado.");
        }

        // With the bus outbox this only queues a row; it is saved in the same transaction as the customer.
        await publisher.Publish(new ClienteCadastrado(customer.Id, customer.Name, customer.Cpf.Digits,
            customer.BirthDate, customer.MonthlyIncome, time.GetUtcNow()), ct);
        if (!await repository.AddAsync(customer, ct))
        {
            return TypedResults.Problem(statusCode: 409, title: "CPF ou e-mail já cadastrado.");
        }

        return TypedResults.Created($"/api/v1/clientes/{customer.Id}", new RegisterCustomerResponse(customer.Id));
    }
}
