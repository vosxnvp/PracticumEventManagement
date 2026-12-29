namespace PracticumEventManagement.Domain.Exceptions;

public class EventAlreadyStartedException : Exception
{
    public EventAlreadyStartedException()
        : base("The event has already started.")
    {
    }
}
