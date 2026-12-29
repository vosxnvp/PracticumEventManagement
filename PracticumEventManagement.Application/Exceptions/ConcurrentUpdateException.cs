namespace PracticumEventManagement.Application.Exceptions;

public sealed class ConcurrentUpdateException : Exception
{
    public ConcurrentUpdateException(Exception innerException)
        : base("The booking or event was modified concurrently. Please retry.", innerException)
    {
    }
}
