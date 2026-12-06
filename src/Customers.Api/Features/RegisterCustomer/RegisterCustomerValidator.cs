using System.Net.Mail;

using Customers.Api.Domain;

namespace Customers.Api.Features.RegisterCustomer;

public static class RegisterCustomerValidator
{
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
        if (string.IsNullOrWhiteSpace(request.Password)) errors["password"] = ["Senha é obrigatória."];

        return errors;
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
