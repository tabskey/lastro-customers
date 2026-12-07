namespace Customers.Api.Features.GetCustomerById;

public record CustomerResponse(Guid Id, string Name, string Cpf, string Email, DateOnly BirthDate, decimal MonthlyIncome);
