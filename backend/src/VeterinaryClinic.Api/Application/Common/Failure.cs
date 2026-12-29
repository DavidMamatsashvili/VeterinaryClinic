namespace VeterinaryClinic.Api.Application.Common;

public enum FailureKind
{
    Invalid,
    NotFound,
    Conflict,
    Forbidden,
}

/// <summary>Why a change was refused. <see cref="Field"/> names the input of an invalid value.</summary>
public sealed record Failure(FailureKind Kind, string Message, string? Field = null);
