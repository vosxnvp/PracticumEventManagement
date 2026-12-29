using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using PracticumEventManagement.Application;
using PracticumEventManagement.Application.Dtos;
using PracticumEventManagement.Application.Interfaces;
using PracticumEventManagement.Application.Services;
using PracticumEventManagement.Domain.Enums;
using PracticumEventManagement.Domain.Exceptions;
using PracticumEventManagement.Infrastructure;
using PracticumEventManagement.Infrastructure.DataAccess;
using PracticumEventManagement.Infrastructure.DataAccess.Repositories;
using PracticumEventManagement.Infrastructure.Security;

namespace PracticumEventManagement.Tests;

public sealed class AuthServiceTests : IDisposable
{
    private const string Password = " Test password! ";
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly IAuthService _auth;
    private readonly AppDbContext _context;

    public AuthServiceTests()
    {
        var services = new ServiceCollection();
        var database = Guid.NewGuid().ToString();
        services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(database));
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddSingleton(new JwtSettings
        {
            Issuer = "test-issuer",
            Audience = "test-api",
            LifetimeMinutes = 15,
            Secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        });
        services.AddApplicationServices();
        services.AddSecurityServices();

        _provider = services.BuildServiceProvider(validateScopes: true);
        _scope = _provider.CreateScope();
        _auth = _scope.ServiceProvider.GetRequiredService<IAuthService>();
        _context = _scope.ServiceProvider.GetRequiredService<AppDbContext>();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }

    [Fact]
    public async Task RegisterAsync_ShouldTrimLoginAndStoreHashWithDefaultRole()
    {
        await _auth.RegisterAsync(new RegisterRequest { Login = " alice ", Password = Password });

        var user = await _context.Users.AsNoTracking().SingleAsync();
        Assert.Equal("alice", user.Login);
        Assert.Equal(UserRole.User, user.Role);
        Assert.NotEqual(Password, user.PasswordHash);
        var hasher = _scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        Assert.True(hasher.Verify(Password, user.PasswordHash));
        Assert.False(hasher.Verify(Password.Trim(), user.PasswordHash));
    }

    [Theory]
    [InlineData(UserRole.User)]
    [InlineData(UserRole.Admin)]
    public async Task LoginAsync_ShouldIssueTokenForStoredUser(UserRole role)
    {
        await _auth.RegisterAsync(new RegisterRequest
        {
            Login = "alice", Password = Password, Role = role
        });

        using var scope = _provider.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var response = await auth.LoginAsync(new LoginRequest { Login = " alice ", Password = Password });

        var user = await _context.Users.AsNoTracking().SingleAsync();
        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(response.Token);
        Assert.Equal(user.Id.ToString("D"), jwt.Subject);
        Assert.Equal("alice", jwt.GetClaim("name").Value);
        Assert.Equal(role.ToString(), jwt.GetClaim("role").Value);
    }

    [Fact]
    public async Task RegisterAsync_ShouldRejectDuplicateWithoutChangingExistingUser()
    {
        await _auth.RegisterAsync(new RegisterRequest { Login = "alice", Password = Password });
        var duplicate = new RegisterRequest
        {
            Login = " alice ", Password = "another password", Role = UserRole.Admin
        };

        await Assert.ThrowsAsync<DuplicateLoginException>(() => _auth.RegisterAsync(duplicate));
        Assert.Equal(UserRole.User, (await _context.Users.SingleAsync()).Role);
    }

    [Theory]
    [InlineData(null, "pass")]
    [InlineData("  ", "pass")]
    [InlineData("alice", null)]
    [InlineData("alice", "  ")]
    public async Task RegisterAsync_ShouldRejectMissingCredentials(string? login, string? password)
    {
        var request = new RegisterRequest { Login = login, Password = password };

        await Assert.ThrowsAsync<ValidationException>(() => _auth.RegisterAsync(request));
        Assert.False(await _context.Users.AnyAsync());
    }

    [Fact]
    public async Task RegisterAsync_ShouldRejectUnknownRole()
    {
        var request = new RegisterRequest
        {
            Login = "alice", Password = Password, Role = (UserRole)99
        };

        await Assert.ThrowsAsync<ValidationException>(() => _auth.RegisterAsync(request));
        Assert.False(await _context.Users.AnyAsync());
    }

    [Fact]
    public async Task LoginAsync_ShouldReturnSameErrorForUnknownLoginAndWrongPassword()
    {
        await _auth.RegisterAsync(new RegisterRequest { Login = "alice", Password = Password });

        var unknown = await Assert.ThrowsAsync<ValidationException>(() =>
            _auth.LoginAsync(new LoginRequest { Login = "bob", Password = Password }));
        var wrong = await Assert.ThrowsAsync<ValidationException>(() =>
            _auth.LoginAsync(new LoginRequest { Login = "alice", Password = "wrong" }));

        Assert.Equal("Invalid login or password.", unknown.Message);
        Assert.Equal(unknown.Message, wrong.Message);
    }
}
