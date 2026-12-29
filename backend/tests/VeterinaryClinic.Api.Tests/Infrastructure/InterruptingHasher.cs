using Microsoft.AspNetCore.Identity;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Tests.Infrastructure;

/// <summary>Runs something between the password check and whatever the application does next.</summary>
public sealed class InterruptingHasher(Action afterVerification) : IPasswordHasher<UserAccount>
{
    private readonly PasswordHasher<UserAccount> _inner = new();

    public string HashPassword(UserAccount user, string password) => _inner.HashPassword(user, password);

    public PasswordVerificationResult VerifyHashedPassword(
        UserAccount user, string hashedPassword, string providedPassword)
    {
        var result = _inner.VerifyHashedPassword(user, hashedPassword, providedPassword);
        afterVerification();
        return result;
    }
}
