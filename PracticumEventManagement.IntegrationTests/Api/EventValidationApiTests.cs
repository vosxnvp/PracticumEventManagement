using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PracticumEventManagement.Application.Dtos;
using PracticumEventManagement.IntegrationTests.Fixtures;

namespace PracticumEventManagement.IntegrationTests.Api;

[Collection("PostgreSQL")]
public class EventValidationApiTests
{
    private readonly PostgreSqlFixture _fixture;

    public EventValidationApiTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Theory]
    [InlineData("POST", 201, 2000, "Title")]
    [InlineData("POST", 200, 2001, "Description")]
    [InlineData("PUT", 201, 2000, "Title")]
    [InlineData("PUT", 200, 2001, "Description")]
    public async Task TooLongField_ShouldReturn400WithoutSaving(
        string method, int titleLength, int descriptionLength, string field)
    {
        await AssertInvalidAsync(method, new string('A', titleLength),
            new string('B', descriptionLength), "2030-01-01T10:00:00Z", "2030-01-01T11:00:00Z", field);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    public async Task SameInstantInDifferentZones_ShouldReturn400WithoutSaving(string method)
    {
        await AssertInvalidAsync(method, "Event", "Details",
            "2030-01-01T10:00:00", "2030-01-01T13:00:00+03:00", "EndAt");
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    public async Task MaxLengthsAndMixedZones_ShouldSaveAndReturnUtc(string method)
    {
        await _fixture.ResetDatabaseAsync();
        await using var app = await TestApiHost.StartAsync(_fixture);
        using var client = await CreateAdminClientAsync(app.Urls.Single());
        var title = new string('A', 200);
        var description = new string('B', 2000);

        // 12:00+03:00 соответствует 09:00 UTC. Время окончания без зоны считаем UTC.
        using var response = await SendAsync(client, method, title, description,
            "2030-01-01T12:00:00+03:00", "2030-01-01T10:00:00");
        Assert.Equal(method == "POST" ? HttpStatusCode.Created : HttpStatusCode.NoContent,
            response.StatusCode);

        await using var db = _fixture.CreateDbContext();
        var saved = await db.Events.SingleAsync();
        Assert.Equal(title, saved.Title);
        Assert.Equal(description, saved.Description);
        Assert.Equal(new DateTime(2030, 1, 1, 9, 0, 0, DateTimeKind.Utc), saved.StartAt);
        Assert.Equal(new DateTime(2030, 1, 1, 10, 0, 0, DateTimeKind.Utc), saved.EndAt);

        var result = method == "POST"
            ? await response.Content.ReadFromJsonAsync<EventResponse>()
            : await client.GetFromJsonAsync<EventResponse>($"/events/{saved.Id}");
        Assert.NotNull(result);
        Assert.Equal(DateTimeKind.Utc, result.StartAt.Kind);
        Assert.Equal(DateTimeKind.Utc, result.EndAt.Kind);
        Assert.Equal(saved.StartAt, result.StartAt);
        Assert.Equal(saved.EndAt, result.EndAt);
    }

    private async Task AssertInvalidAsync(string method, string title, string description,
        string startAt, string endAt, string field)
    {
        await _fixture.ResetDatabaseAsync();
        await using var app = await TestApiHost.StartAsync(_fixture);
        using var client = await CreateAdminClientAsync(app.Urls.Single());
        using var response = await SendAsync(client, method, title, description, startAt, endAt);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(error);
        Assert.Contains(error.Errors.Keys, key => string.Equals(key, field, StringComparison.OrdinalIgnoreCase));

        await using var db = _fixture.CreateDbContext();
        if (method == "POST")
        {
            Assert.False(await db.Events.AnyAsync());
        }
        else
        {
            var original = await db.Events.SingleAsync();
            Assert.Equal("Original", original.Title);
            Assert.Null(original.Description);
            Assert.Equal(new DateTime(2030, 2, 1, 8, 0, 0, DateTimeKind.Utc), original.StartAt);
            Assert.Equal(new DateTime(2030, 2, 1, 9, 0, 0, DateTimeKind.Utc), original.EndAt);
        }
    }

    private static async Task<HttpClient> CreateAdminClientAsync(string url)
    {
        var client = new HttpClient { BaseAddress = new Uri(url) };
        var token = await ApiTestAuth.RegisterAndLoginAsync(client, "event-admin", admin: true);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string method,
        string title, string description, string startAt, string endAt)
    {
        if (method == "POST")
        {
            return await client.PostAsJsonAsync("/events",
                new { title, description, startAt, endAt, totalSeats = 5 });
        }

        using var created = await client.PostAsJsonAsync("/events", new
        {
            title = "Original",
            startAt = "2030-02-01T08:00:00Z",
            endAt = "2030-02-01T09:00:00Z",
            totalSeats = 5
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var item = await created.Content.ReadFromJsonAsync<EventResponse>();
        Assert.NotNull(item);
        return await client.PutAsJsonAsync($"/events/{item.Id}", new { title, description, startAt, endAt });
    }
}
