using Customers.Api.Domain;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Customers.Api.Infrastructure;

public class CustomerRepository(CustomersDbContext db) : ICustomerRepository
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    public Task<Customer?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<Customer?> GetByEmailAsync(string email, CancellationToken ct) =>
        db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Email == email, ct);

    public Task<bool> ExistsAsync(Cpf cpf, string email, CancellationToken ct) =>
        db.Customers.AnyAsync(c => c.Cpf == cpf || c.Email == email, ct);

    public async Task<bool> AddAsync(Customer customer, CancellationToken ct)
    {
        db.Customers.Add(customer);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException
        { Number: UniqueIndexViolation or UniqueConstraintViolation })
        {
            // Also discards the pending outbox rows, so a rejected registration never publishes.
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
