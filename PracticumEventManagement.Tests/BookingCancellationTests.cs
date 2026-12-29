using PracticumEventManagement.Domain.Entities;
using PracticumEventManagement.Domain.Enums;

namespace PracticumEventManagement.Tests;

public class BookingCancellationTests
{
    [Fact]
    public void Cancel_ShouldCancelPendingBooking()
    {
        var booking = new Booking(Guid.NewGuid(), Guid.NewGuid());
        Assert.Equal(BookingStatus.Pending, booking.Status);

        Assert.True(booking.Cancel());

        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        Assert.NotNull(booking.ProcessedAt);
    }

    [Fact]
    public void Cancel_ShouldCancelConfirmedBooking()
    {
        var booking = new Booking(Guid.NewGuid(), Guid.NewGuid());
        booking.Confirm();

        Assert.True(booking.Cancel());
        Assert.Equal(BookingStatus.Cancelled, booking.Status);
    }

    [Fact]
    public void Cancel_ShouldReturnFalse_WhenAlreadyCancelled()
    {
        var booking = new Booking(Guid.NewGuid(), Guid.NewGuid());
        Assert.True(booking.Cancel());
        var processedAt = booking.ProcessedAt;

        Assert.False(booking.Cancel());
        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        Assert.Equal(processedAt, booking.ProcessedAt);
    }

    [Fact]
    public void Cancel_ShouldLeaveRejectedBookingUnchanged()
    {
        var booking = new Booking(Guid.NewGuid(), Guid.NewGuid());
        booking.Reject();
        var processedAt = booking.ProcessedAt;

        Assert.False(booking.Cancel());
        Assert.Equal(BookingStatus.Rejected, booking.Status);
        Assert.Equal(processedAt, booking.ProcessedAt);
    }

    [Fact]
    public void Confirm_ShouldLeaveCancelledBookingUnchanged()
    {
        var booking = new Booking(Guid.NewGuid(), Guid.NewGuid());
        booking.Cancel();
        var processedAt = booking.ProcessedAt;

        booking.Confirm();

        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        Assert.Equal(processedAt, booking.ProcessedAt);
    }

    [Fact]
    public void Reject_ShouldLeaveCancelledBookingUnchanged()
    {
        var booking = new Booking(Guid.NewGuid(), Guid.NewGuid());
        booking.Cancel();
        var processedAt = booking.ProcessedAt;

        booking.Reject();

        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        Assert.Equal(processedAt, booking.ProcessedAt);
    }
}
