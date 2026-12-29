using Microsoft.EntityFrameworkCore;
using PracticumEventManagement.Application;
using PracticumEventManagement.BackgroundServices;
using PracticumEventManagement.Configuration;
using PracticumEventManagement.Infrastructure;
using PracticumEventManagement.Infrastructure.DataAccess;
using PracticumEventManagement.Infrastructure.Security;
using PracticumEventManagement.Middleware;
using PracticumEventManagement.Security;

var builder = WebApplication.CreateBuilder(args);

var jwtSettings = builder.Configuration
    .GetRequiredSection(JwtSettings.SectionName)
    .Get<JwtSettings>()
    ?? throw new InvalidOperationException("JWT settings are missing.");

jwtSettings.Validate();
builder.Services.AddSingleton(jwtSettings);

// Application и Infrastructure
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);

builder.Services.AddJwtAuthentication(jwtSettings);

// HTTP и JSON
builder.Services.AddApiControllers();

// Фоновая обработка бронирований
builder.Services.AddHostedService<BookingProcessingService>();

// OpenAPI
builder.Services.AddApiDocumentation();

var app = builder.Build();

// Применение миграций при запуске
await using (var scope = app.Services.CreateAsyncScope())
{
    var context = scope.ServiceProvider
        .GetRequiredService<AppDbContext>();

    await context.Database.MigrateAsync();
}

// Обработка исключений
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/openapi/v1.json",
            "PracticumEventManagement v1");
    });
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();