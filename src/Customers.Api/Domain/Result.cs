namespace Customers.Api.Domain;

public enum CustomerError { NameRequired, EmailRequired, Underage, NegativeIncome, PasswordHashRequired }

public sealed class Result<T>
{
    private Result(T? value, IReadOnlyList<CustomerError> errors)
    {
        Value = value;
        Errors = errors;
    }

    public bool IsSuccess => Errors.Count == 0;
    public T? Value { get; }
    public IReadOnlyList<CustomerError> Errors { get; }

    public static Result<T> Success(T value) => new(value, []);

    public static Result<T> Failure(IReadOnlyList<CustomerError> errors) => new(default, errors);
}
