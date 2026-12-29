using Microsoft.AspNetCore.Identity;
using PracticumEventManagement.Application.Interfaces;

namespace PracticumEventManagement.Infrastructure.Security;

public sealed class PasswordHasher : IPasswordHasher
{
    // Identity requires a user argument, but hashing happens before User is created.
    private static readonly object UserContext = new();
    private readonly Microsoft.AspNetCore.Identity.PasswordHasher<object> _hasher = new();

    public string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        return _hasher.HashPassword(UserContext, password);
    }

    public bool Verify(string password, string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(passwordHash))
        {
            return false;
        }

        try
        {
            var result = _hasher.VerifyHashedPassword(UserContext, passwordHash, password);

            return result is PasswordVerificationResult.Success
                or PasswordVerificationResult.SuccessRehashNeeded;
        }
        catch (FormatException)
        {
            // A stored hash that is not valid Base64 cannot match a password.
            return false;
        }
    }
}
