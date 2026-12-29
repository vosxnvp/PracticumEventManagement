using PracticumEventManagement.Domain.Enums;
using PracticumEventManagement.Domain.Exceptions;

namespace PracticumEventManagement.Domain.Entities;

public class User
{
    private User()
    {
    }

    public User(string login, string passwordHash, UserRole role = UserRole.User)
    {
        if (string.IsNullOrWhiteSpace(login))
        {
            throw new ValidationException("Login is required.");
        }

        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            throw new ValidationException("Password hash is required.");
        }

        if (!Enum.IsDefined(role))
        {
            throw new ValidationException("Invalid user role.");
        }

        Id = Guid.NewGuid();
        Login = login.Trim();
        PasswordHash = passwordHash;
        Role = role;
    }

    public Guid Id { get; private set; }

    public string Login { get; private set; } = null!;

    public string PasswordHash { get; private set; } = null!;

    public UserRole Role { get; private set; }
}