using System.Text.Json;
using PracticumEventManagement.IntegrationTests.Fixtures;

namespace PracticumEventManagement.IntegrationTests.Api;

[Collection("PostgreSQL")]
public class OpenApiSecurityTests
{
    private readonly PostgreSqlFixture _fixture;

    public OpenApiSecurityTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task OpenApi_ShouldDescribeJwtBearerScheme()
    {
        var document = await GetDocumentAsync();
        var bearer = document.GetProperty("components")
            .GetProperty("securitySchemes")
            .GetProperty("Bearer");

        Assert.Equal("http", bearer.GetProperty("type").GetString());
        Assert.Equal("bearer", bearer.GetProperty("scheme").GetString());
        Assert.Equal("JWT", bearer.GetProperty("bearerFormat").GetString());
    }

    [Fact]
    public async Task OpenApi_ShouldRequireBearerForProtectedOperations()
    {
        var paths = (await GetDocumentAsync()).GetProperty("paths");
        AssertBearer("/events", "post");
        AssertBearer("/events/{id}", "put");
        AssertBearer("/events/{id}", "delete");
        AssertBearer("/events/{id}/book", "post");
        AssertBearer("/bookings/{id}", "get");
        AssertBearer("/bookings/{id}", "delete");

        void AssertBearer(string path, string method)
        {
            var operation = paths.GetProperty(path).GetProperty(method);
            var requirement = Assert.Single(operation.GetProperty("security").EnumerateArray());
            Assert.Empty(requirement.GetProperty("Bearer").EnumerateArray());
        }
    }

    [Fact]
    public async Task OpenApi_ShouldKeepPublicOperationsAnonymous()
    {
        var document = await GetDocumentAsync();
        AssertNoSecurity(document);
        var paths = document.GetProperty("paths");
        AssertNoSecurity(paths.GetProperty("/events").GetProperty("get"));
        AssertNoSecurity(paths.GetProperty("/events/{id}").GetProperty("get"));
        AssertNoSecurity(paths.GetProperty("/auth/register").GetProperty("post"));
        AssertNoSecurity(paths.GetProperty("/auth/login").GetProperty("post"));

        static void AssertNoSecurity(JsonElement element)
        {
            if (element.TryGetProperty("security", out var security))
            {
                Assert.Empty(security.EnumerateArray());
            }
        }
    }

    private async Task<JsonElement> GetDocumentAsync()
    {
        await using var app = await TestApiHost.StartAsync(_fixture);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        var json = await client.GetStringAsync("/openapi/v1.json");
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
