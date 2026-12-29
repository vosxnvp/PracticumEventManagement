using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PracticumEventManagement.Application.Services;
using PracticumEventManagement.Domain.Entities;
using PracticumEventManagement.Domain.Enums;
using PracticumEventManagement.Domain.Exceptions;
using PracticumEventManagement.Infrastructure.DataAccess;
using PracticumEventManagement.Tests.Infrastructure;

namespace PracticumEventManagement.Tests;

public sealed class BookingCancellationServiceTests : IDisposable
{
    private readonly ServiceProvider _provider = TestDbFactory.CreateProvider();
    private readonly IServiceScope _scope;
    private readonly AppDbContext _db;
    private readonly IBookingService _service;
    private readonly Guid _owner = Guid.NewGuid();

    public BookingCancellationServiceTests()
    {
        _scope = _provider.CreateScope();
        _db = _scope.ServiceProvider.GetRequiredService<AppDbContext>();
        _service = _scope.ServiceProvider.GetRequiredService<IBookingService>();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task OwnerOrAdmin_ShouldCancelActiveBooking(bool isAdmin, bool confirmed)
    {
        var id = await CreateBookingAsync();
        if (confirmed)
        {
            await _service.ConfirmBookingAsync(id);
        }

        await _service.CancelBookingAsync(id, isAdmin ? Guid.NewGuid() : _owner, isAdmin);

        await AssertStateAsync(BookingStatus.Cancelled, 2);
    }

    [Fact]
    public async Task OtherUser_ShouldNotChangeBookingOrSeats()
    {
        var id = await CreateBookingAsync();

        await Assert.ThrowsAsync<ForbiddenException>(
            () => _service.CancelBookingAsync(id, Guid.NewGuid(), false));

        Assert.False(_db.ChangeTracker.HasChanges());
        await AssertStateAsync(BookingStatus.Pending, 1);
    }

    [Fact]
    public async Task RepeatedCancellation_ShouldReleaseExactlyOneSeat()
    {
        var id = await CreateBookingAsync();
        var first = await _db.Bookings.SingleAsync();
        await _service.CreateBookingAsync(first.EventId, _owner);
        await _service.CancelBookingAsync(id, _owner, false);
        var processedAt = first.ProcessedAt;

        using var scope = _provider.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IBookingService>();
        await service.CancelBookingAsync(id, _owner, false);

        var saved = await _db.Bookings.AsNoTracking().SingleAsync(b => b.Id == id);
        Assert.NotNull(processedAt);
        Assert.Equal(processedAt, saved.ProcessedAt);
        Assert.Equal(1, (await _db.Events.AsNoTracking().SingleAsync()).AvailableSeats);
    }

    [Fact]
    public async Task OtherUser_ShouldBeForbiddenEvenAfterCancellation()
    {
        var id = await CreateBookingAsync();
        await _service.CancelBookingAsync(id, _owner, false);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => _service.CancelBookingAsync(id, Guid.NewGuid(), false));
    }

    [Fact]
    public async Task RejectedBooking_ShouldRemainRejected()
    {
        var id = await CreateBookingAsync();
        await _service.RejectBookingAsync(id);
        await _service.CancelBookingAsync(id, _owner, false);

        await AssertStateAsync(BookingStatus.Rejected, 2);
    }

    [Fact]
    public async Task HistoricalBooking_ShouldAllowOnlyAdmin()
    {
        var id = await CreateBookingAsync();
        var booking = await _db.Bookings.SingleAsync();
        _db.Entry(booking).Property(b => b.UserId).CurrentValue = null;
        await _db.SaveChangesAsync();

        await Assert.ThrowsAsync<ForbiddenException>(
            () => _service.CancelBookingAsync(id, _owner, false));
        await _service.CancelBookingAsync(id, Guid.NewGuid(), true);

        await AssertStateAsync(BookingStatus.Cancelled, 2);
    }

    [Fact]
    public async Task MissingBooking_ShouldThrowNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(
            () => _service.CancelBookingAsync(Guid.NewGuid(), _owner, false));
    }

    private async Task<Guid> CreateBookingAsync()
    {
        var events = _scope.ServiceProvider.GetRequiredService<IEventService>();
        var start = DateTime.UtcNow.AddDays(1);
        var item = await events.CreateAsync(new Event("Cancellation test")
        {
            StartAt = start,
            EndAt = start.AddHours(1),
            TotalSeats = 2
        });

        return (await _service.CreateBookingAsync(item.Id, _owner)).Id;
    }

    private async Task AssertStateAsync(BookingStatus expected, int availableSeats)
    {
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(expected, (await db.Bookings.SingleAsync()).Status);
        Assert.Equal(availableSeats, (await db.Events.SingleAsync()).AvailableSeats);
    }
}
