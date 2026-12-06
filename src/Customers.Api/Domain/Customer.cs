namespace Customers.Api.Domain;

public sealed class Customer
{
    public const int NameMaxLength = 200;
    public const int EmailMaxLength = 254;
    // decimal(18,2): values must stay below 10^16.
    public const decimal MonthlyIncomeLimit = 10_000_000_000_000_000m;

    private const int MinimumAge = 18;

    private Customer(Guid id, string name, Cpf cpf, string email, DateOnly birthDate, decimal monthlyIncome,
        string passwordHash)
    {
        Id = id;
        Name = name;
        Cpf = cpf;
        Email = email;
        BirthDate = birthDate;
        MonthlyIncome = monthlyIncome;
        PasswordHash = passwordHash;
    }

    public Guid Id { get; }
    public string Name { get; }
    public Cpf Cpf { get; }
    public string Email { get; }
    public DateOnly BirthDate { get; }
    public decimal MonthlyIncome { get; }
    public string PasswordHash { get; }

    public static Result<Customer> Create(string? name, Cpf cpf, string? email, DateOnly birthDate,
        decimal monthlyIncome, string? passwordHash, TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var errors = new List<CustomerError>();

        if (string.IsNullOrWhiteSpace(name)) errors.Add(CustomerError.NameRequired);
        if (string.IsNullOrWhiteSpace(email)) errors.Add(CustomerError.EmailRequired);
        if (AgeOn(birthDate, today) < MinimumAge) errors.Add(CustomerError.Underage);
        if (monthlyIncome < 0) errors.Add(CustomerError.NegativeIncome);
        if (string.IsNullOrWhiteSpace(passwordHash)) errors.Add(CustomerError.PasswordHashRequired);

        if (errors.Count > 0) return Result<Customer>.Failure(errors);

        return Result<Customer>.Success(new Customer(Guid.CreateVersion7(now), name!.Trim(), cpf,
            email!.Trim().ToLowerInvariant(), birthDate, monthlyIncome, passwordHash!));
    }

    private static int AgeOn(DateOnly birthDate, DateOnly today)
    {
        var age = today.Year - birthDate.Year;
        var birthdayPassed = today.Month > birthDate.Month || (today.Month == birthDate.Month && today.Day >= birthDate.Day);
        return birthdayPassed ? age : age - 1;
    }
}
