using System.Security.Cryptography;
using PracticumEventManagement.Infrastructure.Security;

namespace PracticumEventManagement.Tests;

public class JwtSettingsTests
{
    [Fact]
    public void Validate_ShouldAccept256BitKey()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var settings = CreateSettings(Convert.ToBase64String(key));

        settings.Validate();

        Assert.Equal(key, settings.GetSigningKeyBytes());
    }

    [Theory]
    [InlineData("")]
    [InlineData("invalid-base64!")]
    [InlineData("YWJj")]
    public void Validate_ShouldRejectInvalidSecretWithoutExposingIt(string secret)
    {
        var error = Assert.Throws<InvalidOperationException>(CreateSettings(secret).Validate);

        Assert.Contains("Jwt:Secret", error.Message);
        if (secret.Length > 0)
            Assert.DoesNotContain(secret, error.Message);
    }

    [Theory]
    [InlineData(" ", "api", 60, "Jwt:Issuer")]
    [InlineData("issuer", "", 60, "Jwt:Audience")]
    [InlineData("issuer", "api", 0, "Jwt:LifetimeMinutes")]
    [InlineData("issuer", "api", -1, "Jwt:LifetimeMinutes")]
    public void Validate_ShouldRejectInvalidMetadata(
        string issuer, string audience, int minutes, string field)
    {
        var secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var settings = CreateSettings(secret, issuer, audience, minutes);

        var error = Assert.Throws<InvalidOperationException>(settings.Validate);

        Assert.Contains(field, error.Message);
    }

    private static JwtSettings CreateSettings(
        string secret, string issuer = "issuer", string audience = "api", int minutes = 60)
    {
        return new JwtSettings
        {
            Issuer = issuer,
            Audience = audience,
            LifetimeMinutes = minutes,
            Secret = secret
        };
    }
}
