using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using PracticumEventManagement.Application.Interfaces;
using PracticumEventManagement.Domain.Entities;

namespace PracticumEventManagement.Infrastructure.Security;

public sealed class JwtTokenService : IJwtTokenService
{
    private readonly JwtSettings _settings;
    private readonly TimeProvider _clock;
    private readonly SigningCredentials _credentials;
    private readonly JsonWebTokenHandler _handler = new();

    public JwtTokenService(JwtSettings settings, TimeProvider clock)
    {
        _settings = settings;
        _clock = clock;
        _credentials = new SigningCredentials(
            new SymmetricSecurityKey(settings.GetSigningKeyBytes()),
            SecurityAlgorithms.HmacSha256);
    }

    public string GenerateToken(User user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var now = _clock.GetUtcNow().UtcDateTime;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _settings.Issuer,
            Audience = _settings.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddMinutes(_settings.LifetimeMinutes),
            SigningCredentials = _credentials,
            Claims = new Dictionary<string, object>
            {
                ["sub"] = user.Id.ToString("D"),
                ["name"] = user.Login,
                ["role"] = user.Role.ToString(),
                ["jti"] = Guid.NewGuid().ToString("N")
            }
        };

        return _handler.CreateToken(descriptor);
    }
}
