namespace VeterinaryClinic.Api.Application.Common;

public static class Money
{
    /// <summary>Why the amount cannot be stored as entered, or null. Amounts are refused, not rounded.</summary>
    public static Failure? Check(decimal amount, string field) =>
        decimal.Round(amount, 2) != amount
            ? new Failure(FailureKind.Invalid, "An amount can have at most two decimal places.", field)
            : null;
}
