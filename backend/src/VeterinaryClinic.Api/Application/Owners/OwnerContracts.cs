using VeterinaryClinic.Api.Application.Common;

namespace VeterinaryClinic.Api.Application.Owners;

public sealed record OwnerDetails(int Id, string FullName, string Phone, string? Email, DateTimeOffset? ArchivedAt);

/// <summary>The editable attributes of an owner.</summary>
public sealed record OwnerData(string FullName, string Phone, string? Email);

/// <summary>Either the owner after a change, or why nothing changed.</summary>
public sealed record OwnerResult(OwnerDetails? Owner, Failure? Failure)
{
    public static implicit operator OwnerResult(Failure failure) => new(null, failure);
}
