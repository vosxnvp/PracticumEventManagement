namespace PracticumEventManagement.Infrastructure.Security;

public sealed class JwtSettings
{
    public const string SectionName = "Jwt";
    private const int MinimumKeyBytes = 32;

    public string Issuer { get; init; } = string.Empty;
    public string Audience { get; init; } = string.Empty;
    public int LifetimeMinutes { get; init; }
    public string Secret { get; init; } = string.Empty;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Issuer))
            throw new InvalidOperationException("Jwt:Issuer is required.");

        if (string.IsNullOrWhiteSpace(Audience))
            throw new InvalidOperationException("Jwt:Audience is required.");

        if (LifetimeMinutes <= 0)
            throw new InvalidOperationException("Jwt:LifetimeMinutes must be positive.");

        if (string.IsNullOrWhiteSpace(Secret))
            throw new InvalidOperationException(
                "Jwt:Secret is required. In Development run scripts/Initialize-JwtSecret.ps1.");

        if (GetSigningKeyBytes().Length < MinimumKeyBytes)
            throw new InvalidOperationException(
                $"Jwt:Secret must contain at least {MinimumKeyBytes} bytes after Base64 decoding.");
    }

    public byte[] GetSigningKeyBytes()
    {
        try
        {
            return Convert.FromBase64String(Secret);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("Jwt:Secret must be valid Base64.");
        }
    }
}
