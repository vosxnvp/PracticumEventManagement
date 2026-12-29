using PracticumEventManagement.Application.Dtos;

namespace PracticumEventManagement.Application.Services;

public interface IBookingService
{
    Task<BookingInfo> CreateBookingAsync(Guid eventId, Guid userId);

    Task CancelBookingAsync(
        Guid bookingId,
        Guid userId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<BookingInfo> GetBookingByIdAsync(Guid bookingId);

    Task<IReadOnlyCollection<BookingInfo>> GetPendingBookingsAsync();

    Task ConfirmBookingAsync(Guid bookingId);

    Task RejectBookingAsync(Guid bookingId);
}