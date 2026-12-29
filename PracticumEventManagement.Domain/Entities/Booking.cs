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

    // Historical bookings have no known owner.
    public Guid? UserId { get; private set; }

    public BookingStatus Status { get; private set; } = BookingStatus.Pending;

    public DateTime CreatedAt { get; set; }

    public DateTime? ProcessedAt { get; set; }

    public Event? Event { get; set; }

    public void Confirm()
    {
        if (Status != BookingStatus.Pending)
        {
            return;
        }

        Status = BookingStatus.Confirmed;
        ProcessedAt = DateTime.UtcNow;
    }

    public void Reject()
    {
        if (Status != BookingStatus.Pending)
        {
            return;
        }

        Status = BookingStatus.Rejected;
        ProcessedAt = DateTime.UtcNow;
    }

    public bool Cancel()
    {
        if (Status is not (BookingStatus.Pending or BookingStatus.Confirmed))
        {
            return false;
        }

        Status = BookingStatus.Cancelled;
        ProcessedAt = DateTime.UtcNow;
        return true;
    }
}