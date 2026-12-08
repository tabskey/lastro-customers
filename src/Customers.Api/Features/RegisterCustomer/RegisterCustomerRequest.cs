namespace Customers.Api.Features.RegisterCustomer;

public sealed record RegisterCustomerRequest(
    string? Name, string? Cpf, string? Email, DateOnly? BirthDate, decimal? MonthlyIncome, string? Password)
{
    // The generated record ToString would print the password and the CPF.
    public sealed override string ToString() => "RegisterCustomerRequest { redacted }";
}

public sealed record RegisterCustomerResponse(Guid Id);
