using Customers.Api.Domain;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Customers.Api.Infrastructure;

public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.Cpf)
            .HasConversion(
                cpf => cpf.Digits,
                digits => ParseCpf(digits))
            .HasColumnType("varchar(11)")
            .HasMaxLength(11)
            .IsUnicode(false)
            .IsRequired();
        builder.HasIndex(c => c.Cpf).IsUnique();

        builder.Property(c => c.Email).HasMaxLength(Customer.EmailMaxLength).IsRequired();
        builder.HasIndex(c => c.Email).IsUnique();

        builder.Property(c => c.Name).HasMaxLength(Customer.NameMaxLength).IsRequired();
        builder.Property(c => c.PasswordHash).HasMaxLength(200).IsRequired();
        builder.Property(c => c.MonthlyIncome).HasColumnType("decimal(18,2)");
        builder.Property(c => c.BirthDate).HasColumnType("date");
    }

    private static Cpf ParseCpf(string digits) =>
        Cpf.TryCreate(digits, out var cpf)
            ? cpf
            : throw new InvalidOperationException("Invalid CPF stored in database.");
}
