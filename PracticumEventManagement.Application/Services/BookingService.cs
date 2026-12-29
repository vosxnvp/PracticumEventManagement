using PracticumEventManagement.Application.Dtos;
using PracticumEventManagement.Application.Interfaces;
using PracticumEventManagement.Domain.Entities;
using PracticumEventManagement.Domain.Enums;
using PracticumEventManagement.Domain.Exceptions;

namespace PracticumEventManagement.Application.Services;

public class BookingService : IBookingService
{
    private const int MaxActiveBookingsPerUser = 10;
    private static readonly SemaphoreSlim BookingSemaphore = new(1, 1);

    private readonly IEventRepository _eventRepository;
    private readonly IBookingRepository _bookingRepository;
    private readonly TimeProvider _clock;

    public BookingService(
        IEventRepository eventRepository,
        IBookingRepository bookingRepository,
        TimeProvider clock)
    {
        _eventRepository = eventRepository;
        _bookingRepository = bookingRepository;
        _clock = clock;
    }

    public async Task<BookingInfo> CreateBookingAsync(Guid eventId, Guid userId)
    {
        if (userId == Guid.Empty)
        {
            throw new ValidationException("User id is required.");
        }

        await BookingSemaphore.WaitAsync();

        try
        {
            return await BookingWriteRetry.RunAsync<BookingInfo>(() => CreateOnceAsync(eventId, userId));
        }
        finally
        {
            BookingSemaphore.Release();
        }
    }

    private async Task<BookingInfo> CreateOnceAsync(Guid eventId, Guid userId)
    {
        var eventItem = await _eventRepository
            .GetTrackedByIdAsync(eventId)
            ?? throw new NotFoundException(
                $"Event with id {eventId} was not found.");

        var activeCount = await _bookingRepository.CountActiveByUserAsync(userId);
        var now = _clock.GetUtcNow().UtcDateTime;
        if (eventItem.StartAt <= now)
        {
            throw new EventAlreadyStartedException();
        }

        if (activeCount >= MaxActiveBookingsPerUser)
        {
            throw new ActiveBookingLimitExceededException(MaxActiveBookingsPerUser);
        }

        if (!eventItem.TryReserveSeats())
        {
            throw new NoAvailableSeatsException(
                "No available seats for this event");
        }

        var booking = new Booking(eventId, userId)
        {
            Id = Guid.NewGuid(),
            CreatedAt = now,
            ProcessedAt = null
        };

        await _bookingRepository.AddAsync(booking);

        // Save event and booking changes in one transaction.
        await _bookingRepository.SaveChangesAsync();

        return ToBookingInfo(booking);
    }

    public async Task CancelBookingAsync(
        Guid bookingId,
        Guid userId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new ForbiddenException();
        }

        await BookingSemaphore.WaitAsync(cancellationToken);
        try
        {
            await BookingWriteRetry.RunAsync(
                () => CancelOnceAsync(bookingId, userId, isAdmin, cancellationToken));
        }
        finally
        {
            BookingSemaphore.Release();
        }
    }

    private async Task CancelOnceAsync(
        Guid bookingId, Guid userId, bool isAdmin, CancellationToken cancellationToken)
    {
        var booking = await GetTrackedBookingAsync(bookingId, cancellationToken);

        if (!isAdmin && booking.UserId != userId)
        {
            throw new ForbiddenException();
        }

        if (booking.Status is BookingStatus.Cancelled or BookingStatus.Rejected)
        {
            return;
        }

        var eventItem = await _eventRepository
            .GetTrackedByIdAsync(booking.EventId, cancellationToken)
            ?? throw new NotFoundException(
                $"Event with id {booking.EventId} was not found.");

        if (booking.Cancel())
        {
            eventItem.ReleaseSeats();
            await _bookingRepository.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<BookingInfo> GetBookingByIdAsync(Guid bookingId)
    {
        var booking = await _bookingRepository
            .GetByIdAsync(bookingId)
            ?? throw new NotFoundException(
                $"Booking with id {bookingId} was not found.");

        return ToBookingInfo(booking);
    }

    public async Task<IReadOnlyCollection<BookingInfo>> GetPendingBookingsAsync()
    {
        var pendingBookings = await _bookingRepository.GetPendingAsync();

        return pendingBookings
            .Select(ToBookingInfo)
            .ToArray();
    }

    public Task ConfirmBookingAsync(Guid bookingId)
    {
        return BookingWriteRetry.RunAsync(() => ConfirmOnceAsync(bookingId));
    }

    private async Task ConfirmOnceAsync(Guid bookingId)
    {
        var booking = await GetTrackedBookingAsync(bookingId);

        booking.Confirm();

        await _bookingRepository.SaveChangesAsync();
    }


    public Task RejectBookingAsync(Guid bookingId)
    {
        return BookingWriteRetry.RunAsync(() => RejectOnceAsync(bookingId));
    }

    private async Task RejectOnceAsync(Guid bookingId)
    {
        var booking = await GetTrackedBookingAsync(bookingId);

        if (booking.Status != BookingStatus.Pending)
        {
            return;
        }

        var eventItem = await _eventRepository
            .GetTrackedByIdAsync(booking.EventId);

        booking.Reject();

        if (eventItem is not null)
        {
            eventItem.ReleaseSeats();
        }

        // Both entities are saved through one scoped DbContext.
        await _bookingRepository.SaveChangesAsync();
    }


    private async Task<Booking> GetTrackedBookingAsync(
        Guid bookingId,
        CancellationToken cancellationToken = default)
    {
        return await _bookingRepository
            .GetTrackedByIdAsync(bookingId, cancellationToken)
            ?? throw new NotFoundException(
                $"Booking with id {bookingId} was not found.");
    }

    private static BookingInfo ToBookingInfo(Booking booking)
    {
        return new BookingInfo
        {
            Id = booking.Id,
            EventId = booking.EventId,
            Status = booking.Status,
            CreatedAt = booking.CreatedAt,
            ProcessedAt = booking.ProcessedAt
        };
    }
}
