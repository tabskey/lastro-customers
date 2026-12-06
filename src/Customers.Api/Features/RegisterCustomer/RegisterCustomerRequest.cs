namespace Customers.Api.Features.RegisterCustomer;

public sealed record RegisterCustomerRequest(
    string? Name, string? Cpf, string? Email, DateOnly? BirthDate, decimal? MonthlyIncome, string? Password);

public sealed record RegisterCustomerResponse(Guid Id);
