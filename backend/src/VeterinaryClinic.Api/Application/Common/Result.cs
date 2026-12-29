namespace VeterinaryClinic.Api.Application.Common;

/// <summary>Either a value after a change, or why nothing changed.</summary>
public sealed record Result<T>(T? Value, Failure? Failure)
{
    public static implicit operator Result<T>(Failure failure) => new(default, failure);

    public static Result<T> Success(T value) => new(value, null);
}
