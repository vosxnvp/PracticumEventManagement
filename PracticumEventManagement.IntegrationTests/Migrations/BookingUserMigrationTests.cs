using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PracticumEventManagement.Domain.Enums;
using PracticumEventManagement.IntegrationTests.Fixtures;

namespace PracticumEventManagement.IntegrationTests.Migrations;

[Collection("PostgreSQL")]
public class BookingUserMigrationTests
{
    private readonly PostgreSqlFixture _fixture;

    public BookingUserMigrationTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task AddBookingUser_ShouldPreserveExistingBookingWithoutAssigningOwner()
    {
        var eventId = Guid.NewGuid();
        var bookingId = Guid.NewGuid();
        var createdAt = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        var processedAt = createdAt.AddMinutes(1);

        await using (var context = _fixture.CreateDbContext())
        {
            await context.Database.EnsureDeletedAsync();
            var migrator = context.GetService<IMigrator>();
            await migrator.MigrateAsync("20261229160000_AddUsers");

            await context.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO users (id, login, password_hash, role)
                VALUES ({Guid.NewGuid()}, 'existing', 'test-hash', 'User');
                """);

            await context.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO events (id, title, start_at, end_at, total_seats, available_seats)
                VALUES ({eventId}, 'Before migration', {createdAt.AddDays(1)},
                        {createdAt.AddDays(2)}, 5, 4);
                """);

            await context.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO bookings (id, event_id, status, created_at, processed_at)
                VALUES ({bookingId}, {eventId}, 'Confirmed', {createdAt}, {processedAt});
                """);

            await migrator.MigrateAsync("20261229170000_AddBookingUser");
        }

        await using var check = _fixture.CreateDbContext();
        var booking = await check.Bookings.SingleAsync(b => b.Id == bookingId);
        Assert.Null(booking.UserId);
        Assert.Equal(eventId, booking.EventId);
        Assert.Equal(BookingStatus.Confirmed, booking.Status);
        Assert.Equal(createdAt, booking.CreatedAt);
        Assert.Equal(processedAt, booking.ProcessedAt);
        Assert.Equal(4, (await check.Events.SingleAsync(e => e.Id == eventId)).AvailableSeats);
        Assert.Equal(1, await check.Users.CountAsync());
    }
}
