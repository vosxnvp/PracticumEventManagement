using PracticumEventManagement.Domain.Entities;
using PracticumEventManagement.Domain.Enums;
using PracticumEventManagement.Domain.Exceptions;

namespace PracticumEventManagement.Tests;

public class BookingTests
{

    [Fact]
    public void Constructor_ShouldSetEventIdAndUserId()
    {
        var eventId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var booking = new Booking(eventId, userId);

        Assert.Equal(eventId, booking.EventId);
        Assert.Equal(userId, booking.UserId);
    }

    [Fact]
    public void Constructor_ShouldThrowValidationException_WhenUserIdIsEmpty()
    {
        Assert.Throws<ValidationException>(() =>
            new Booking(Guid.NewGuid(), Guid.Empty));
    }

    [Fact]
    public void Confirm_ShouldSetConfirmedStatusAndProcessedAt()
    {
        // Arrange
        var booking = new Booking(Guid.NewGuid())
        {
            Id = Guid.NewGuid(),
            Status = BookingStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        // Act
        booking.Confirm();

        // Assert
        Assert.Equal(BookingStatus.Confirmed, booking.Status);
        Assert.NotNull(booking.ProcessedAt);
    }

    [Fact]
    public void Reject_ShouldSetRejectedStatusAndProcessedAt()
    {
        // Arrange
        var booking = new Booking(Guid.NewGuid())
        {
            Id = Guid.NewGuid(),
            Status = BookingStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        // Act
        booking.Reject();

        // Assert
        Assert.Equal(BookingStatus.Rejected, booking.Status);
        Assert.NotNull(booking.ProcessedAt);
    }
}