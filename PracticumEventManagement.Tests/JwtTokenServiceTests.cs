using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using PracticumEventManagement.Application.Interfaces;
using PracticumEventManagement.Domain.Entities;
using PracticumEventManagement.Domain.Enums;
using PracticumEventManagement.Infrastructure;
using PracticumEventManagement.Infrastructure.Security;

namespace PracticumEventManagement.Tests;

public class JwtTokenServiceTests
{
    private readonly JwtSettings _settings = new()
    {
        Issuer = "test-issuer",
        Audience = "test-api",
        LifetimeMinutes = 17,
        Secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
    };

    private readonly JsonWebTokenHandler _handler = new() { MapInboundClaims = false };

    [Theory]
    [InlineData(UserRole.User)]
    [InlineData(UserRole.Admin)]
    public async Task GenerateToken_ShouldAuthenticateUserWithExpectedRole(UserRole role)
    {
        var user = new User("test-login", "test-hash", role);
        var token = Generate(user);

        var result = await _handler.ValidateTokenAsync(token, ValidationParameters());

        Assert.True(result.IsValid, result.Exception?.Message);
        var identity = result.ClaimsIdentity;
        Assert.Equal(user.Id.ToString("D"), identity.FindFirst("sub")?.Value);
        Assert.Equal(user.Login, identity.Name);
        Assert.True(new System.Security.Claims.ClaimsPrincipal(identity).IsInRole(role.ToString()));
        Assert.Equal(SecurityAlgorithms.HmacSha256, _handler.ReadJsonWebToken(token).Alg);
    }

    [Fact]
    public void GenerateToken_ShouldUseConfiguredLifetimeAndUtcClock()
    {
        var now = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var token = Generate(new User("test", "hash"), new FixedClock(now));

        var jwt = _handler.ReadJsonWebToken(token);

        Assert.Equal(now.UtcDateTime, jwt.IssuedAt);
        Assert.Equal(now.UtcDateTime, jwt.ValidFrom);
        Assert.Equal(now.AddMinutes(_settings.LifetimeMinutes).UtcDateTime, jwt.ValidTo);
    }

    [Fact]
    public void GenerateToken_ShouldIssueUniqueIdsForSameUserAtSameTime()
    {
        var clock = new FixedClock(DateTimeOffset.UtcNow);
        var user = new User("test", "hash");

        var first = _handler.ReadJsonWebToken(Generate(user, clock));
        var second = _handler.ReadJsonWebToken(Generate(user, clock));

        Assert.False(string.IsNullOrWhiteSpace(first.Id));
        Assert.False(string.IsNullOrWhiteSpace(second.Id));
        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void GenerateToken_ShouldOmitPasswordHashAndSigningSecret()
    {
        var user = new User("test", "unique-hash-marker");
        var jwt = _handler.ReadJsonWebToken(Generate(user));

        Assert.DoesNotContain(jwt.Claims, claim =>
            claim.Type.Contains("password", StringComparison.OrdinalIgnoreCase) ||
            claim.Value == user.PasswordHash || claim.Value == _settings.Secret);
    }

    [Fact]
    public async Task Validation_ShouldRejectDifferentSigningKey()
    {
        var parameters = ValidationParameters();
        parameters.IssuerSigningKey = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32));

        var result = await _handler.ValidateTokenAsync(Generate(new User("test", "hash")), parameters);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Validation_ShouldRejectWrongIssuer()
    {
        var parameters = ValidationParameters();
        parameters.ValidIssuer = "other-issuer";

        var result = await _handler.ValidateTokenAsync(Generate(new User("test", "hash")), parameters);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Validation_ShouldRejectWrongAudience()
    {
        var parameters = ValidationParameters();
        parameters.ValidAudience = "other-api";

        var result = await _handler.ValidateTokenAsync(Generate(new User("test", "hash")), parameters);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Validation_ShouldRejectExpiredToken()
    {
        var clock = new FixedClock(DateTimeOffset.UtcNow.AddHours(-1));
        var token = Generate(new User("test", "hash"), clock);

        var result = await _handler.ValidateTokenAsync(token, ValidationParameters());

        Assert.False(result.IsValid);
        Assert.IsType<SecurityTokenExpiredException>(result.Exception);
    }

    [Fact]
    public void AddSecurityServices_ShouldResolveJwtTokenService()
    {
        var services = new ServiceCollection();
        services.AddSingleton(_settings);
        services.AddSecurityServices();
        using var provider = services.BuildServiceProvider();

        Assert.IsType<JwtTokenService>(provider.GetRequiredService<IJwtTokenService>());
    }

    private string Generate(User user, TimeProvider? clock = null)
    {
        var service = new JwtTokenService(_settings, clock ?? TimeProvider.System);
        return service.GenerateToken(user);
    }

    private TokenValidationParameters ValidationParameters() => new()
    {
        RequireSignedTokens = true,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(_settings.GetSigningKeyBytes()),
        ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
        ValidateIssuer = true,
        ValidIssuer = _settings.Issuer,
        ValidateAudience = true,
        ValidAudience = _settings.Audience,
        RequireExpirationTime = true,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero,
        NameClaimType = "name",
        RoleClaimType = "role"
    };

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
