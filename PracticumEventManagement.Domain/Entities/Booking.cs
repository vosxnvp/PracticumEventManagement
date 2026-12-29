using PracticumEventManagement.Domain.Enums;
using PracticumEventManagement.Domain.Exceptions;

namespace PracticumEventManagement.Domain.Entities;

public class Booking
{
    private Booking()
    {
    }

    public Booking(Guid eventId)
    {
        EventId = eventId;
    }

    public Booking(Guid eventId, Guid userId)
        : this(eventId)
    {
        if (userId == Guid.Empty)
        {
            throw new ValidationException("User id is required.");
        }

        UserId = userId;
    }

    public Guid Id { get; set; }

    public Guid EventId { get; set; }

    public Guid UserId { get; }

    public BookingStatus Status { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? ProcessedAt { get; set; }

    public Event? Event { get; set; }

    public void Confirm()
    {
        Status = BookingStatus.Confirmed;
        ProcessedAt = DateTime.UtcNow;
    }

    public void Reject()
    {
        Status = BookingStatus.Rejected;
        ProcessedAt = DateTime.UtcNow;
    }
}