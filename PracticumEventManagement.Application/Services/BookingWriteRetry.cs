using PracticumEventManagement.Application.Exceptions;

namespace PracticumEventManagement.Application.Services;

internal static class BookingWriteRetry
{
    private const int MaxAttempts = 3;

    // Each attempt must read the entities again and repeat all business checks.
    public static async Task<T> RunAsync<T>(Func<Task<T>> operation)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await operation();
            }
            catch (ConcurrentUpdateException) when (attempt < MaxAttempts)
            {
                // The repository discarded the conflicting tracked state.
            }
        }
    }

    public static Task RunAsync(Func<Task> operation)
    {
        return RunAsync<bool>(async () =>
        {
            await operation();
            return true;
        });
    }
}
