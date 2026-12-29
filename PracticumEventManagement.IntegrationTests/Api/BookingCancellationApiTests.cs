using System.Net;
using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PracticumEventManagement.Application.Interfaces;
using PracticumEventManagement.Domain.Entities;
using PracticumEventManagement.Domain.Enums;
using PracticumEventManagement.IntegrationTests.Fixtures;

namespace PracticumEventManagement.IntegrationTests.Api;

[Collection("PostgreSQL")]
public class BookingCancellationApiTests
{
    private readonly PostgreSqlFixture _fixture;

    public BookingCancellationApiTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task DeleteBooking_ShouldEnforceJwtOwnershipAndReleaseSeatsOnce()
    {
        await _fixture.ResetDatabaseAsync();
        var owner = new User("owner", "test-hash");
        var other = new User("other", "test-hash");
        var admin = new User("admin", "test-hash", UserRole.Admin);
        var item = new Event("API test")
        {
            Id = Guid.NewGuid(),
            StartAt = DateTime.UtcNow.AddDays(1),
            EndAt = DateTime.UtcNow.AddDays(2),
            TotalSeats = 2,
            AvailableSeats = 0
        };

        Booking CreateBooking() => new Booking(item.Id, owner.Id)
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow
        };

        var first = CreateBooking();
        var second = CreateBooking();
        second.Confirm();
        await using (var db = _fixture.CreateDbContext())
        {
            db.Users.AddRange(owner, other, admin);
            db.Events.Add(item);
            db.Bookings.AddRange(first, second);
            await db.SaveChangesAsync();
        }

        await using var app = await TestApiHost.StartAsync(_fixture);
        var tokens = app.Services.GetRequiredService<IJwtTokenService>();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        var url = $"/bookings/{first.Id}";

        async Task CheckDeleteAsync(string path, User? actor, HttpStatusCode expected)
        {
            using var request = new HttpRequestMessage(HttpMethod.Delete, path);
            if (actor is not null)
            {
                request.Headers.Authorization =
                    new AuthenticationHeaderValue("Bearer", tokens.GenerateToken(actor));
            }

            using var response = await client.SendAsync(request);
            Assert.Equal(expected, response.StatusCode);
        }

        using var anonymous = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        await CheckDeleteAsync(url, null, HttpStatusCode.Unauthorized);
        await CheckDeleteAsync($"/bookings/{Guid.NewGuid()}", owner, HttpStatusCode.NotFound);
        await CheckDeleteAsync(url + "?isAdmin=true", other, HttpStatusCode.Forbidden);
        await CheckDeleteAsync(url, owner, HttpStatusCode.NoContent);
        await CheckDeleteAsync(url, owner, HttpStatusCode.NoContent);
        await CheckDeleteAsync(url, other, HttpStatusCode.Forbidden);

        await using var check = _fixture.CreateDbContext();
        Assert.Equal(1, (await check.Events.AsNoTracking().SingleAsync()).AvailableSeats);

        await CheckDeleteAsync($"/bookings/{second.Id}", admin, HttpStatusCode.NoContent);
        Assert.Equal(2, (await check.Events.AsNoTracking().SingleAsync()).AvailableSeats);
        Assert.Equal(2, await check.Bookings.CountAsync(b => b.Status == BookingStatus.Cancelled));
    }
}
