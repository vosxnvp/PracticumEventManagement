using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PracticumEventManagement.Application.Services;
using PracticumEventManagement.Domain.Entities;
using PracticumEventManagement.Domain.Enums;
using PracticumEventManagement.Domain.Exceptions;
using PracticumEventManagement.Infrastructure.DataAccess;
using PracticumEventManagement.Tests.Infrastructure;

namespace PracticumEventManagement.Tests;

public sealed class BookingLimitTests : IDisposable
{
    private readonly ServiceProvider _provider = TestDbFactory.CreateProvider();
    private readonly IServiceScope _scope;
    private readonly IBookingService _service;
    private readonly AppDbContext _db;
    private readonly Guid _userId = Guid.NewGuid();

    public BookingLimitTests()
    {
        _scope = _provider.CreateScope();
        _service = _scope.ServiceProvider.GetRequiredService<IBookingService>();
        _db = _scope.ServiceProvider.GetRequiredService<AppDbContext>();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }

    [Fact]
    public async Task TenthBooking_ShouldSucceedAndPersistOwner()
    {
        var item = await CreateEventAsync();
        await BookAsync(item.Id, 10);

        var rows = await _db.Bookings.AsNoTracking().ToListAsync();
        Assert.Equal(10, rows.Count);
        Assert.All(rows, b => Assert.Equal(_userId, b.UserId));
        Assert.Equal(10, item.AvailableSeats);
    }

    [Fact]
    public async Task EleventhBooking_ShouldFailAcrossEventsWithoutReservingSeat()
    {
        var first = await CreateEventAsync();
        var second = await CreateEventAsync();
        await BookAsync(first.Id, 10);

        var error = await Assert.ThrowsAsync<ActiveBookingLimitExceededException>(
            () => _service.CreateBookingAsync(second.Id, _userId));

        Assert.Contains("10", error.Message);
        Assert.Equal(20, second.AvailableSeats);
        Assert.False(_db.ChangeTracker.HasChanges());
        Assert.Equal(10, await _db.Bookings.CountAsync());
    }

    [Fact]
    public async Task AnotherUser_ShouldHaveIndependentLimit()
    {
        var item = await CreateEventAsync();
        await BookAsync(item.Id, 10);
        var other = Guid.NewGuid();

        var booking = await _service.CreateBookingAsync(item.Id, other);

        Assert.Equal(other, (await _db.Bookings.SingleAsync(b => b.Id == booking.Id)).UserId);
        Assert.Equal(9, item.AvailableSeats);
    }

    [Fact]
    public async Task ConfirmedBookings_ShouldCountTowardsLimit()
    {
        var item = await CreateEventAsync();
        await BookAsync(item.Id, 10);
        var first = await _db.Bookings.FirstAsync();
        await _service.ConfirmBookingAsync(first.Id);

        await Assert.ThrowsAsync<ActiveBookingLimitExceededException>(
            () => _service.CreateBookingAsync(item.Id, _userId));
    }

    [Theory]
    [InlineData(BookingStatus.Cancelled)]
    [InlineData(BookingStatus.Rejected)]
    public async Task InactiveBooking_ShouldFreeOneSlot(BookingStatus status)
    {
        var item = await CreateEventAsync();
        await BookAsync(item.Id, 10);
        var first = await _db.Bookings.FirstAsync();
        if (status == BookingStatus.Cancelled)
        {
            Assert.True(first.Cancel());
            item.ReleaseSeats();
            await _db.SaveChangesAsync();
        }
        else
        {
            await _service.RejectBookingAsync(first.Id);
        }

        await _service.CreateBookingAsync(item.Id, _userId);
        await Assert.ThrowsAsync<ActiveBookingLimitExceededException>(
            () => _service.CreateBookingAsync(item.Id, _userId));
        Assert.Equal(10, item.AvailableSeats);
    }

    [Fact]
    public async Task EmptyUserId_ShouldFailBeforeReservingSeat()
    {
        var item = await CreateEventAsync();
        await Assert.ThrowsAsync<ValidationException>(
            () => _service.CreateBookingAsync(item.Id, Guid.Empty));
        Assert.Equal(20, item.AvailableSeats);
        Assert.False(await _db.Bookings.AnyAsync());
    }

    [Fact]
    public async Task ConcurrentRequests_ShouldAllowOnlyOneTenthBooking()
    {
        var item = await CreateEventAsync();
        await BookAsync(item.Id, 9);
        var start = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<bool> TryBookAsync()
        {
            using var scope = _provider.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IBookingService>();
            await start.Task;
            try
            {
                await service.CreateBookingAsync(item.Id, _userId);
                return true;
            }
            catch (ActiveBookingLimitExceededException)
            {
                return false;
            }
        }

        var attempts = new[] { TryBookAsync(), TryBookAsync() };
        start.SetResult(true);
        var results = await Task.WhenAll(attempts);

        Assert.Single(results, success => success);
        Assert.Equal(10, await _db.Bookings.CountAsync());
        Assert.Equal(10, (await _db.Events.AsNoTracking().SingleAsync()).AvailableSeats);
    }

    private async Task BookAsync(Guid eventId, int count)
    {
        for (var i = 0; i < count; i++)
        {
            await _service.CreateBookingAsync(eventId, _userId);
        }
    }

    private Task<Event> CreateEventAsync()
    {
        var start = DateTime.UtcNow.AddDays(1);
        return _scope.ServiceProvider.GetRequiredService<IEventService>().CreateAsync(
            new Event("Limit test") { StartAt = start, EndAt = start.AddHours(1), TotalSeats = 20 });
    }
}
