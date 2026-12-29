namespace PracticumEventManagement.Domain.Exceptions;

public class ActiveBookingLimitExceededException : Exception
{
    public ActiveBookingLimitExceededException(int limit)
        : base($"The limit of {limit} active bookings has been reached.")
    {
    }
}
