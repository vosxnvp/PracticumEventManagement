using Microsoft.EntityFrameworkCore;
using Npgsql;
using PracticumEventManagement.Application.Interfaces;
using PracticumEventManagement.Domain.Entities;
using PracticumEventManagement.Domain.Exceptions;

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
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "ux_users_login"
            })
        {
            // A concurrent request may have registered the same login after our lookup.
            foreach (var entry in ex.Entries.Where(e => e.Entity is User && e.State == EntityState.Added))
            {
                entry.State = EntityState.Detached;
            }

            throw new DuplicateLoginException();
        }
    }
}
