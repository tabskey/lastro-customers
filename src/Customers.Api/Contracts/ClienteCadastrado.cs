// The namespace must be identical in every repo: MassTransit routes by full type name.
namespace Lastro.Contracts;

public record ClienteCadastrado(
    Guid CustomerId, string Name, string Cpf, DateOnly BirthDate, decimal MonthlyIncome, DateTimeOffset OccurredAt);
