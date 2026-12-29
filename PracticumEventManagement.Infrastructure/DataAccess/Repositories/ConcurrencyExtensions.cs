using Microsoft.EntityFrameworkCore;
using PracticumEventManagement.Application.Exceptions;

namespace PracticumEventManagement.Infrastructure.DataAccess.Repositories;

internal static class ConcurrencyExtensions
{
    public static async Task SaveWithConcurrencyCheckAsync(
        this AppDbContext context, CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            // Discard the whole failed unit of work, including any seat change or pending insert.
            context.ChangeTracker.Clear();
            throw new ConcurrentUpdateException(exception);
        }
    }
}
