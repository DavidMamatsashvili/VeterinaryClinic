namespace VeterinaryClinic.Api.Domain;

/// <summary>
/// A signed-in session. The session cookie is valid only while its row exists and has not expired,
/// so removing the row rejects every copy of the cookie.
/// </summary>
public sealed class UserSession
{
    public Guid Id { get; set; }

    public int UserAccountId { get; set; }

    public UserAccount UserAccount { get; set; } = null!;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }
}
