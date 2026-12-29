using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using PracticumEventManagement.Application.Dtos;
using PracticumEventManagement.Domain.Entities;
using PracticumEventManagement.Domain.Enums;
using PracticumEventManagement.Infrastructure.Security;
using PracticumEventManagement.IntegrationTests.Fixtures;

namespace PracticumEventManagement.IntegrationTests.Api;

[Collection("PostgreSQL")]
public class EventAuthorizationApiTests
{
    private readonly PostgreSqlFixture _fixture;

    public EventAuthorizationApiTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task Management_ShouldRejectAnonymousInvalidAndNonAdminRequests(string verb)
    {
        await _fixture.ResetDatabaseAsync();
        var id = await SeedEventAsync();
        await using var app = await TestApiHost.StartAsync(_fixture);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        var userToken = await RegisterAndLoginAsync(client, "reader");

        // A correctly shaped Admin token signed with an unrelated key must fail authentication.
        var otherIssuer = new JwtTokenService(new JwtSettings
        {
            Issuer = "test-issuer",
            Audience = "test-api",
            LifetimeMinutes = 10,
            Secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        }, TimeProvider.System);
        var invalidToken = otherIssuer.GenerateToken(new User("admin", "test-hash", UserRole.Admin));

        async Task CheckAsync(string? token, HttpStatusCode expected)
        {
            var path = verb == "POST" ? "/events" : $"/events/{id}";
            using var request = new HttpRequestMessage(new HttpMethod(verb), path);
            if (verb != "DELETE")
            {
                request.Content = JsonContent.Create(EventBody("Unauthorized change"));
            }

            if (token is not null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            using var response = await client.SendAsync(request);
            Assert.Equal(expected, response.StatusCode);
            if (expected == HttpStatusCode.Unauthorized)
            {
                Assert.Contains(response.Headers.WwwAuthenticate, header => header.Scheme == "Bearer");
            }
        }

        await CheckAsync(null, HttpStatusCode.Unauthorized);
        await CheckAsync(invalidToken, HttpStatusCode.Unauthorized);
        await CheckAsync(userToken, HttpStatusCode.Forbidden);

        await using var db = _fixture.CreateDbContext();
        var original = await db.Events.SingleAsync();
        Assert.Equal(id, original.Id);
        Assert.Equal("Original", original.Title);
        Assert.Equal(5, original.AvailableSeats);
    }

    [Fact]
    public async Task Admin_ShouldCreateUpdateAndDeleteEvent()
    {
        await _fixture.ResetDatabaseAsync();
        await using var app = await TestApiHost.StartAsync(_fixture);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        var token = await RegisterAndLoginAsync(client, "manager", admin: true);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var create = await client.PostAsJsonAsync("/events", EventBody("Created"));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var item = await create.Content.ReadFromJsonAsync<EventResponse>();
        Assert.NotNull(item);
        Assert.NotEqual(Guid.Empty, item.Id);
        var path = $"/events/{item.Id}";
        Assert.NotNull(create.Headers.Location);
        Assert.Equal(path, new Uri(client.BaseAddress!, create.Headers.Location).AbsolutePath);

        using var update = await client.PutAsJsonAsync(path, EventBody("Updated"));
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        var updated = await client.GetFromJsonAsync<EventResponse>(path);
        Assert.NotNull(updated);
        Assert.Equal("Updated", updated.Title);

        using var delete = await client.DeleteAsync(path);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        using var missing = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task PublicReadAndAuthenticatedBooking_ShouldRemainAvailable()
    {
        await _fixture.ResetDatabaseAsync();
        var id = await SeedEventAsync();
        await using var app = await TestApiHost.StartAsync(_fixture);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var list = await client.GetAsync("/events");
        using var details = await client.GetAsync($"/events/{id}");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);

        var path = $"/events/{id}/book";
        using var denied = await client.PostAsync(path, null);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);

        var token = await RegisterAndLoginAsync(client, "buyer");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var accepted = await client.PostAsync(path, null);
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);

        await using var db = _fixture.CreateDbContext();
        var user = await db.Users.SingleAsync();
        var booking = await db.Bookings.SingleAsync();
        Assert.Equal(UserRole.User, user.Role);
        Assert.Equal(user.Id, booking.UserId);
        Assert.Equal(id, booking.EventId);
        Assert.Equal(4, (await db.Events.SingleAsync()).AvailableSeats);
    }

    private static async Task<string> RegisterAndLoginAsync(HttpClient client, string login, bool admin = false)
    {
        const string password = "Test-only-123!";
        var body = new Dictionary<string, string> { ["login"] = login, ["password"] = password };
        if (admin)
        {
            body["role"] = "Admin";
        }

        using var registration = await client.PostAsJsonAsync("/auth/register", body);
        Assert.Equal(HttpStatusCode.NoContent, registration.StatusCode);
        using var response = await client.PostAsJsonAsync("/auth/login", new { login, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(result);
        Assert.False(string.IsNullOrWhiteSpace(result.Token));
        return result.Token;
    }

    private static CreateEventRequest EventBody(string title)
    {
        var start = DateTime.UtcNow.AddDays(1);
        return new CreateEventRequest
        {
            Title = title, StartAt = start, EndAt = start.AddHours(1), TotalSeats = 5
        };
    }

    private async Task<Guid> SeedEventAsync()
    {
        await using var db = _fixture.CreateDbContext();
        var start = DateTime.UtcNow.AddDays(1);
        var item = new Event("Original")
        {
            Id = Guid.NewGuid(), StartAt = start, EndAt = start.AddHours(1),
            TotalSeats = 5, AvailableSeats = 5
        };
        db.Events.Add(item);
        await db.SaveChangesAsync();
        return item.Id;
    }
}
