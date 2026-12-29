using System.Net;
using System.Net.Http.Json;
using PracticumEventManagement.Application.Dtos;

namespace PracticumEventManagement.IntegrationTests.Api;

internal static class ApiTestAuth
{
    public static async Task<string> RegisterAndLoginAsync(HttpClient client, string login, bool admin = false)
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
}
