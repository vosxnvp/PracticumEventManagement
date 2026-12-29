using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using PracticumEventManagement.Application;
using PracticumEventManagement.Configuration;
using PracticumEventManagement.Controllers;
using PracticumEventManagement.Infrastructure;
using PracticumEventManagement.Infrastructure.Security;
using PracticumEventManagement.IntegrationTests.Fixtures;
using PracticumEventManagement.Middleware;
using PracticumEventManagement.Security;

namespace PracticumEventManagement.IntegrationTests.Api;

internal static class TestApiHost
{
    public static async Task<WebApplication> StartAsync(PostgreSqlFixture fixture)
    {
        // Use the real controllers and JWT configuration, without the background worker.
        var settings = new JwtSettings
        {
            Issuer = "test-issuer",
            Audience = "test-api",
            LifetimeMinutes = 10,
            Secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        };
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration["ConnectionStrings:DefaultConnection"] = fixture.ConnectionString;
        builder.Services.AddSingleton(settings);
        builder.Services.AddApplicationServices();
        builder.Services.AddInfrastructureServices(builder.Configuration);
        builder.Services.AddJwtAuthentication(settings);
        builder.Services.AddApiControllers().AddApplicationPart(typeof(BookingsController).Assembly);
        builder.Services.AddApiDocumentation();

        var app = builder.Build();
        app.UseMiddleware<ExceptionHandlingMiddleware>();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        app.MapOpenApi();
        try
        {
            await app.StartAsync();
            return app;
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }
}
