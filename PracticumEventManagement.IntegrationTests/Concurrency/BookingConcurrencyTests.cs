using Microsoft.EntityFrameworkCore;
using PracticumEventManagement.Application.Exceptions;
using PracticumEventManagement.Application.Services;
using PracticumEventManagement.Domain.Entities;
using PracticumEventManagement.Domain.Enums;
using PracticumEventManagement.Domain.Exceptions;
using PracticumEventManagement.Infrastructure.DataAccess;
using PracticumEventManagement.Infrastructure.DataAccess.Repositories;
using PracticumEventManagement.IntegrationTests.Fixtures;

namespace PracticumEventManagement.IntegrationTests.Concurrency;

[Collection("PostgreSQL")]
public class BookingConcurrencyTests : IAsyncLifetime
{
    private readonly PostgreSqlFixture _fixture;
    private readonly User _owner = new("owner", "test-hash");
    private readonly Guid _eventId = Guid.NewGuid();
    private readonly Guid _first = Guid.NewGuid();
    private readonly Guid _second = Guid.NewGuid();

    public BookingConcurrencyTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        await _fixture.ResetDatabaseAsync();
        await using var db = _fixture.CreateDbContext();
        db.Users.Add(_owner);
        db.Events.Add(new Event("Concurrency test")
        {
            Id = _eventId,
            StartAt = DateTime.UtcNow.AddDays(1),
            EndAt = DateTime.UtcNow.AddDays(2),
            TotalSeats = 3,
            AvailableSeats = 1
        });

        foreach (var id in new[] { _first, _second })
        {
            db.Bookings.Add(new Booking(_eventId, _owner.Id)
            {
                Id = id,
                CreatedAt = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task StaleConfirmation_ShouldFailInEfCore()
    {
        await using var stale = _fixture.CreateDbContext();
        var pending = await stale.Bookings.SingleAsync(b => b.Id == _first);
        await CancelInAnotherContextAsync(_first);

        pending.Confirm();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => stale.SaveChangesAsync());

        await AssertStateAsync(BookingStatus.Cancelled, BookingStatus.Pending, 2);
    }

    [Fact]
    public async Task Processor_ShouldSkipStaleConfirmationWithoutErrorRecovery()
    {
        await using var worker = _fixture.CreateDbContext();
        await worker.Bookings.SingleAsync(b => b.Id == _first);
        await CancelInAnotherContextAsync(_first);

        var result = await Processor(worker).ProcessAsync(_first, CancellationToken.None);

        Assert.Null(result);
        Assert.Empty(worker.ChangeTracker.Entries());
        await AssertStateAsync(BookingStatus.Cancelled, BookingStatus.Pending, 2);
    }

    [Fact]
    public async Task Cancellation_ShouldRetryWhenConfirmationWins()
    {
        await using var request = _fixture.CreateDbContext();
        await request.Bookings.SingleAsync(b => b.Id == _first);
        await using var worker = _fixture.CreateDbContext();
        var result = await Processor(worker).ProcessAsync(_first, CancellationToken.None);
        Assert.Equal(BookingStatus.Confirmed, result);

        await Service(request).CancelBookingAsync(_first, _owner.Id, false);

        await AssertStateAsync(BookingStatus.Cancelled, BookingStatus.Pending, 2);
    }

    [Fact]
    public async Task TwoCancellationsOfSameBooking_ShouldReturnOneSeat()
    {
        await using var request = _fixture.CreateDbContext();
        await request.Bookings.SingleAsync(b => b.Id == _first);
        await CancelInAnotherContextAsync(_first);

        await Service(request).CancelBookingAsync(_first, _owner.Id, false);

        await AssertStateAsync(BookingStatus.Cancelled, BookingStatus.Pending, 2);
    }

    [Fact]
    public async Task TwoDifferentCancellations_ShouldReturnBothSeats()
    {
        await using var request = _fixture.CreateDbContext();
        await request.Events.SingleAsync();
        await CancelInAnotherContextAsync(_first);

        await Service(request).CancelBookingAsync(_second, _owner.Id, false);

        await AssertStateAsync(BookingStatus.Cancelled, BookingStatus.Cancelled, 3);
    }

    [Fact]
    public async Task Recovery_ShouldNotRejectOrReleaseAgainAfterCancellation()
    {
        await using var worker = _fixture.CreateDbContext();
        await worker.Bookings.SingleAsync(b => b.Id == _first);
        await CancelInAnotherContextAsync(_first);

        await Processor(worker).RejectAfterErrorAsync(_first, CancellationToken.None);

        await AssertStateAsync(BookingStatus.Cancelled, BookingStatus.Pending, 2);
    }

    [Fact]
    public async Task StaleReservation_ShouldRecheckSeatsAndRollBackFailedInsert()
    {
        await using var request = _fixture.CreateDbContext();
        await request.Events.SingleAsync();
        await using var winner = _fixture.CreateDbContext();
        await Service(winner).CreateBookingAsync(_eventId, _owner.Id);

        await Assert.ThrowsAsync<NoAvailableSeatsException>(
            () => Service(request).CreateBookingAsync(_eventId, _owner.Id));

        await using var check = _fixture.CreateDbContext();
        Assert.Equal(3, await check.Bookings.CountAsync());
        Assert.Equal(0, (await check.Events.SingleAsync()).AvailableSeats);
    }

    [Fact]
    public async Task Repository_ShouldTranslateConflictAndDiscardFailedChanges()
    {
        await using var stale = _fixture.CreateDbContext();
        var item = await stale.Events.SingleAsync();
        await CancelInAnotherContextAsync(_first);
        Assert.True(item.TryReserveSeats());

        var error = await Assert.ThrowsAsync<ConcurrentUpdateException>(
            () => new BookingRepository(stale).SaveChangesAsync());

        Assert.IsType<DbUpdateConcurrencyException>(error.InnerException);
        Assert.Empty(stale.ChangeTracker.Entries());
        await AssertStateAsync(BookingStatus.Cancelled, BookingStatus.Pending, 2);
    }

    [Fact]
    public async Task PersistentConflict_ShouldStopAfterThreeAttempts()
    {
        await using var request = _fixture.CreateDbContext();
        var attempts = 0;
        request.SavingChanges += (_, _) =>
        {
            attempts++;
            throw new DbUpdateConcurrencyException("Simulated persistent conflict.");
        };

        await Assert.ThrowsAsync<ConcurrentUpdateException>(
            () => Service(request).CancelBookingAsync(_first, _owner.Id, false));

        Assert.Equal(3, attempts);
        await AssertStateAsync(BookingStatus.Pending, BookingStatus.Pending, 1);
    }

    private async Task CancelInAnotherContextAsync(Guid id)
    {
        await using var db = _fixture.CreateDbContext();
        await Service(db).CancelBookingAsync(id, _owner.Id, false);
    }

    private static BookingService Service(AppDbContext db) =>
        new(new EventRepository(db), new BookingRepository(db), TimeProvider.System);

    private static BookingProcessor Processor(AppDbContext db) =>
        new(new BookingRepository(db), new EventRepository(db));

    private async Task AssertStateAsync(BookingStatus first, BookingStatus second, int seats)
    {
        await using var db = _fixture.CreateDbContext();
        Assert.Equal(first, (await db.Bookings.SingleAsync(b => b.Id == _first)).Status);
        Assert.Equal(second, (await db.Bookings.SingleAsync(b => b.Id == _second)).Status);
        Assert.Equal(seats, (await db.Events.SingleAsync()).AvailableSeats);
    }
}
