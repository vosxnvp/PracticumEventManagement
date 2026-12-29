using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PracticumEventManagement.Application.Services;
using PracticumEventManagement.Domain.Entities;
using PracticumEventManagement.Domain.Enums;
using PracticumEventManagement.Domain.Exceptions;
using PracticumEventManagement.Infrastructure.DataAccess;
using PracticumEventManagement.Tests.Infrastructure;

namespace PracticumEventManagement.Tests;

public class BookingStartTimeTests
{
    private static readonly Guid TestUserId = Guid.NewGuid();

    private static readonly DateTimeOffset Now =
        new(2027, 5, 10, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(-120)] // Finished an hour ago.
    [InlineData(-1)]   // In progress.
    [InlineData(0)]    // Exactly at the start time.
    public async Task CreateBookingAsync_ShouldRejectStartedEventWithoutReservingSeat(
        int startOffsetMinutes)
    {
        using var provider = TestDbFactory.CreateProvider(new FixedClock(Now));
        using var scope = provider.CreateScope();
        var services = scope.ServiceProvider;
        var item = await CreateEventAsync(services, Now.AddMinutes(startOffsetMinutes));
        var bookings = services.GetRequiredService<IBookingService>();

        await Assert.ThrowsAsync<EventAlreadyStartedException>(
            () => bookings.CreateBookingAsync(item.Id, TestUserId));

        Assert.Equal(1, item.AvailableSeats);
        var context = services.GetRequiredService<AppDbContext>();
        Assert.False(context.ChangeTracker.HasChanges());

        using var check = provider.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.Bookings.AnyAsync());
        Assert.Equal(1, (await db.Events.SingleAsync()).AvailableSeats);
    }

    [Fact]
    public async Task CreateBookingAsync_ShouldAllowBookingJustBeforeStart()
    {
        using var provider = TestDbFactory.CreateProvider(new FixedClock(Now));
        using var scope = provider.CreateScope();
        var services = scope.ServiceProvider;
        var item = await CreateEventAsync(services, Now.AddSeconds(1));
        var bookings = services.GetRequiredService<IBookingService>();

        var booking = await bookings.CreateBookingAsync(item.Id, TestUserId);

        Assert.Equal(Now.UtcDateTime, booking.CreatedAt);
        Assert.Equal(BookingStatus.Pending, booking.Status);
        Assert.Equal(0, item.AvailableSeats);
    }

    [Fact]
    public async Task CreateBookingAsync_ShouldCheckStartTimeBeforeSeatAvailability()
    {
        var clock = new FixedClock(Now);
        using var provider = TestDbFactory.CreateProvider(clock);
        using var scope = provider.CreateScope();
        var services = scope.ServiceProvider;
        var item = await CreateEventAsync(services, Now.AddMinutes(1));
        var bookings = services.GetRequiredService<IBookingService>();
        await bookings.CreateBookingAsync(item.Id, TestUserId);

        clock.Now = Now.AddMinutes(1);
        await Assert.ThrowsAsync<EventAlreadyStartedException>(
            () => bookings.CreateBookingAsync(item.Id, TestUserId));

        var db = services.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Bookings.CountAsync());
        Assert.Equal(0, item.AvailableSeats);
    }

    private static Task<Event> CreateEventAsync(IServiceProvider services, DateTimeOffset start)
    {
        return services.GetRequiredService<IEventService>().CreateAsync(new Event("Test event")
        {
            StartAt = start.UtcDateTime,
            EndAt = start.AddHours(1).UtcDateTime,
            TotalSeats = 1
        });
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
