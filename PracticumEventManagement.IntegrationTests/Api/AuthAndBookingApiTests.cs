using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PracticumEventManagement.Domain.Entities;
using PracticumEventManagement.Domain.Enums;
using PracticumEventManagement.IntegrationTests.Fixtures;

namespace PracticumEventManagement.IntegrationTests.Api;

[Collection("PostgreSQL")]
public class AuthAndBookingApiTests
{
    private readonly PostgreSqlFixture _fixture;

    public AuthAndBookingApiTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Register_ShouldRejectMissingFieldsAndUnknownRole()
    {
        await _fixture.ResetDatabaseAsync();
        await using var app = await TestApiHost.StartAsync(_fixture);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        object[] invalidRequests =
        {
            new { password = "test-password" },
            new { login = "alice", password = "  " },
            new { login = "alice", password = "test-password", role = "Unknown" },
            new { login = "alice", password = "test-password", role = 99 }
        };

        foreach (var body in invalidRequests)
        {
            using var response = await client.PostAsJsonAsync("/auth/register", body);
            await ReadErrorAsync(response, HttpStatusCode.BadRequest);
        }

        await using var db = _fixture.CreateDbContext();
        Assert.False(await db.Users.AnyAsync());
    }

    [Fact]
    public async Task DuplicateRegistration_ShouldNotChangeRoleOrPassword()
    {
        await _fixture.ResetDatabaseAsync();
        await using var app = await TestApiHost.StartAsync(_fixture);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        var original = new { login = "alice", password = "original-password" };
        using var created = await client.PostAsJsonAsync("/auth/register", original);
        Assert.Equal(HttpStatusCode.NoContent, created.StatusCode);

        using var duplicate = await client.PostAsJsonAsync("/auth/register",
            new { login = " alice ", password = "other-password", role = "Admin" });
        await ReadErrorAsync(duplicate, HttpStatusCode.BadRequest);

        using var login = await client.PostAsJsonAsync("/auth/login", original);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        await using var db = _fixture.CreateDbContext();
        Assert.Equal(UserRole.User, (await db.Users.SingleAsync()).Role);
    }

    [Fact]
    public async Task Login_ShouldReturnSameErrorForUnknownLoginAndWrongPassword()
    {
        await _fixture.ResetDatabaseAsync();
        await using var app = await TestApiHost.StartAsync(_fixture);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        await ApiTestAuth.RegisterAndLoginAsync(client, "alice");

        using var wrong = await client.PostAsJsonAsync("/auth/login",
            new { login = "alice", password = "wrong" });
        using var unknown = await client.PostAsJsonAsync("/auth/login",
            new { login = "missing", password = "wrong" });
        var first = await ReadErrorAsync(wrong, HttpStatusCode.BadRequest);
        var second = await ReadErrorAsync(unknown, HttpStatusCode.BadRequest);
        Assert.Equal("Invalid login or password.", first.Detail);
        Assert.Equal(first.Detail, second.Detail);
        Assert.Equal(first.Title, second.Title);
    }

    [Fact]
    public async Task AuthenticatedRequests_ShouldReturn404ForMissingResources()
    {
        await _fixture.ResetDatabaseAsync();
        await using var app = await TestApiHost.StartAsync(_fixture);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        await SignInAsync(client, "reader");

        using var missingEvent = await client.PostAsync($"/events/{Guid.NewGuid()}/book", null);
        await ReadErrorAsync(missingEvent, HttpStatusCode.NotFound);
        using var missingBooking = await client.GetAsync($"/bookings/{Guid.NewGuid()}");
        await ReadErrorAsync(missingBooking, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task StartedEvent_ShouldReturn400AndKeepSeat()
    {
        await _fixture.ResetDatabaseAsync();
        var id = await SeedAsync(1, DateTime.UtcNow.AddMinutes(-10));
        await using var app = await TestApiHost.StartAsync(_fixture);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        await SignInAsync(client, "reader");

        using var response = await client.PostAsync($"/events/{id}/book", null);
        var error = await ReadErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal("Event already started", error.Title);
        await using var db = _fixture.CreateDbContext();
        Assert.False(await db.Bookings.AnyAsync());
        Assert.Equal(1, (await db.Events.SingleAsync()).AvailableSeats);
    }

    [Fact]
    public async Task SoldOutEvent_ShouldReturn409ThenAllowBookingAfterCancellation()
    {
        await _fixture.ResetDatabaseAsync();
        var id = await SeedAsync(1, DateTime.UtcNow.AddDays(1));
        await using var app = await TestApiHost.StartAsync(_fixture);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        await SignInAsync(client, "reader");
        var path = $"/events/{id}/book";
        var first = await BookAsync(client, path);

        using var full = await client.PostAsync(path, null);
        var error = await ReadErrorAsync(full, HttpStatusCode.Conflict);
        Assert.Equal("No available seats", error.Title);

        using var cancelled = await client.DeleteAsync($"/bookings/{first}");
        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
        var saved = await client.GetFromJsonAsync<JsonElement>($"/bookings/{first}");
        Assert.Equal("Cancelled", saved.GetProperty("status").GetString());
        Assert.NotEqual(first, await BookAsync(client, path));
    }

    [Fact]
    public async Task Limit_ShouldReturn409WithoutTakingSeatAndRemainIndependentForOtherUser()
    {
        await _fixture.ResetDatabaseAsync();
        var id = await SeedAsync(12, DateTime.UtcNow.AddDays(1));
        await using var app = await TestApiHost.StartAsync(_fixture);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        await SignInAsync(client, "first");
        var path = $"/events/{id}/book";
        var first = await BookAsync(client, path);
        for (var i = 1; i < 10; i++)
        {
            await BookAsync(client, path);
        }

        using var blocked = await client.PostAsync(path, null);
        var error = await ReadErrorAsync(blocked, HttpStatusCode.Conflict);
        Assert.Equal("Active booking limit exceeded", error.Title);
        Assert.NotNull(error.Detail);
        Assert.Contains("10", error.Detail);
        await using var db = _fixture.CreateDbContext();
        Assert.Equal(10, await db.Bookings.CountAsync());
        Assert.Equal(2, (await db.Events.AsNoTracking().SingleAsync()).AvailableSeats);

        using var other = new HttpClient { BaseAddress = client.BaseAddress };
        await SignInAsync(other, "second");
        await BookAsync(other, path);
        using var cancelled = await client.DeleteAsync($"/bookings/{first}");
        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
        await BookAsync(client, path);
        Assert.Equal(1, (await db.Events.AsNoTracking().SingleAsync()).AvailableSeats);
        Assert.Equal(11, await db.Bookings.CountAsync(b => b.Status == BookingStatus.Pending));
    }

    private static async Task<ProblemDetails> ReadErrorAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(error);
        Assert.Equal((int)expected, error.Status);
        return error;
    }

    private static async Task SignInAsync(HttpClient client, string login)
    {
        var token = await ApiTestAuth.RegisterAndLoginAsync(client, login);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    private static async Task<Guid> BookAsync(HttpClient client, string path)
    {
        using var response = await client.PostAsync(path, null);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var data = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = data.GetProperty("id").GetGuid();
        Assert.Equal("Pending", data.GetProperty("status").GetString());
        Assert.Equal($"/bookings/{id}", response.Headers.Location?.OriginalString);
        return id;
    }

    private async Task<Guid> SeedAsync(int seats, DateTime start)
    {
        await using var db = _fixture.CreateDbContext();
        var item = new Event("API test")
        {
            Id = Guid.NewGuid(), StartAt = start, EndAt = start.AddHours(1),
            TotalSeats = seats, AvailableSeats = seats
        };
        db.Events.Add(item);
        await db.SaveChangesAsync();
        return item.Id;
    }
}
