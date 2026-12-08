using System.Net.Mail;

using Customers.Api.Domain;
using Customers.Api.Infrastructure.Security;

namespace Customers.Api.Features.RegisterCustomer;

public static class RegisterCustomerValidator
{
    // NIST SP 800-63B rev. 4 §3.1.1.2: single-factor passwords SHALL be at least 15 characters; no composition rules.
    private const int PasswordMinLength = 15;
    private const int PasswordMaxLength = 128;

    public static Dictionary<string, string[]> Validate(RegisterCustomerRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Name)) errors["name"] = ["Nome é obrigatório."];
        else if (request.Name.Trim().Length > Customer.NameMaxLength)
            errors["name"] = [$"Nome deve ter no máximo {Customer.NameMaxLength} caracteres."];
        if (!Cpf.TryCreate(request.Cpf, out _)) errors["cpf"] = ["CPF inválido."];
        if (!IsValidEmail(request.Email)) errors["email"] = ["E-mail inválido."];
        if (request.BirthDate is null) errors["birthDate"] = ["Data de nascimento é obrigatória."];
        if (request.MonthlyIncome is null) errors["monthlyIncome"] = ["Renda mensal é obrigatória."];
        else if (decimal.Round(request.MonthlyIncome.Value, 2) != request.MonthlyIncome)
            errors["monthlyIncome"] = ["Renda mensal deve ter no máximo 2 casas decimais."];
        else if (request.MonthlyIncome >= Customer.MonthlyIncomeLimit)
            errors["monthlyIncome"] = ["Renda mensal excede o valor máximo permitido."];
        var passwordError = ValidatePassword(request);
        if (passwordError is not null) errors["password"] = [passwordError];

        return errors;
    }

    private static string? ValidatePassword(RegisterCustomerRequest request)
    {
        var raw = request.Password;
        if (string.IsNullOrWhiteSpace(raw)) return "Senha é obrigatória.";
        // DoS guard: NFC never shrinks realistic text below about half; over-rejecting heavily decomposed input is acceptable.
        if (raw.Length > 2 * PasswordMaxLength) return $"Senha deve ter no máximo {PasswordMaxLength} caracteres.";

        var password = PasswordHashing.Normalize(raw);
        var runes = password.EnumerateRunes().ToArray();
        if (runes.Length < PasswordMinLength) return $"Senha deve ter no mínimo {PasswordMinLength} caracteres.";
        if (runes.Length > PasswordMaxLength) return $"Senha deve ter no máximo {PasswordMaxLength} caracteres.";
        if (runes.All(r => r == runes[0])) return "Senha muito fraca.";

        var trimmed = password.Trim();
        if (CommonPasswords.Contains(trimmed)) return "Senha muito comum.";

        // Equality with the CPF is impossible: it has 11 or 14 characters and the minimum is 15.
        return string.Equals(trimmed, request.Email?.Trim(), StringComparison.OrdinalIgnoreCase)
            ? "Senha não pode ser igual ao e-mail."
            : null;
    }

    // Requiring the parsed address to equal the input rejects display-name forms ("Ana <a@b.com>").
    private static bool IsValidEmail(string? email)
    {
        var trimmed = email?.Trim();
        return !string.IsNullOrEmpty(trimmed)
            && trimmed.Length <= Customer.EmailMaxLength
            && MailAddress.TryCreate(trimmed, out var address)
            && address.Address == trimmed;
    }
}
