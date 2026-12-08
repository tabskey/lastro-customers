using Customers.Api.Domain;

using Microsoft.AspNetCore.Identity;

namespace Customers.Api.Infrastructure.Security;

// Verified when the e-mail is unknown so response time does not reveal which e-mails exist.
public class DummyPasswordHash(IPasswordHasher<Customer> hasher)
{
    public string Value { get; } = hasher.HashPassword(null!, "dummy-password-for-timing");
}
