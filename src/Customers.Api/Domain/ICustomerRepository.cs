namespace Customers.Api.Domain;

public interface ICustomerRepository
{
    Task<bool> ExistsAsync(Cpf cpf, string email, CancellationToken ct);

    /// <summary>Returns false when the database rejects the customer for a unique violation (CPF or e-mail).</summary>
    Task<bool> AddAsync(Customer customer, CancellationToken ct);
}
