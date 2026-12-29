using Microsoft.EntityFrameworkCore;
using PracticumEventManagement.Application.Interfaces;
using PracticumEventManagement.Domain.Entities;

namespace PracticumEventManagement.Infrastructure.DataAccess.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly AppDbContext _context;

    public UserRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<User?> GetByLoginAsync(
        string login,
        CancellationToken cancellationToken = default)
    {
        var trimmedLogin = login.Trim();

        return _context.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Login == trimmedLogin, cancellationToken);
    }

    public async Task AddAsync(
        User user,
        CancellationToken cancellationToken = default)
    {
        await _context.Users.AddAsync(user, cancellationToken);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }
}
