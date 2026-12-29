using PracticumEventManagement.Application.Dtos;
using PracticumEventManagement.Application.Interfaces;
using PracticumEventManagement.Domain.Entities;
using PracticumEventManagement.Domain.Exceptions;

namespace PracticumEventManagement.Application.Services;

public sealed class AuthService : IAuthService
{
    private readonly IUserRepository _users;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenService _tokens;

    public AuthService(
        IUserRepository users,
        IPasswordHasher passwordHasher,
        IJwtTokenService tokens)
    {
        _users = users;
        _passwordHasher = passwordHasher;
        _tokens = tokens;
    }

    public async Task RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Login) || string.IsNullOrWhiteSpace(request.Password))
        {
            throw new ValidationException("Login and password are required.");
        }

        if (!Enum.IsDefined(request.Role))
        {
            throw new ValidationException("Invalid user role.");
        }

        var login = request.Login.Trim();
        if (await _users.GetByLoginAsync(login, cancellationToken) is not null)
        {
            throw new DuplicateLoginException();
        }

        var hash = _passwordHasher.Hash(request.Password);
        var user = new User(login, hash, request.Role);

        await _users.AddAsync(user, cancellationToken);
        await _users.SaveChangesAsync(cancellationToken);
    }

    public async Task<LoginResponse> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        const string invalidCredentials = "Invalid login or password.";

        if (string.IsNullOrWhiteSpace(request.Login) || string.IsNullOrWhiteSpace(request.Password))
        {
            throw new ValidationException(invalidCredentials);
        }

        var user = await _users.GetByLoginAsync(request.Login.Trim(), cancellationToken);

        if (user is null || !_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            throw new ValidationException(invalidCredentials);
        }

        return new LoginResponse(_tokens.GenerateToken(user));
    }
}
