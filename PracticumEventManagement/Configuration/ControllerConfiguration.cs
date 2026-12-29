using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using PracticumEventManagement.Domain.Enums;

namespace PracticumEventManagement.Configuration;

public static class ControllerConfiguration
{
    public static IMvcBuilder AddApiControllers(this IServiceCollection services)
    {
        return services
            .AddControllers()
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.Converters.Add(
                    new JsonStringEnumConverter<BookingStatus>());
            })
            .ConfigureApiBehaviorOptions(options =>
            {
                options.InvalidModelStateResponseFactory = context =>
                {
                    var problemDetails = new ValidationProblemDetails(
                        context.ModelState)
                    {
                        Status = StatusCodes.Status400BadRequest,
                        Title = "Validation error"
                    };

                    return new BadRequestObjectResult(problemDetails)
                    {
                        ContentTypes =
                        {
                            "application/problem+json"
                        }
                    };
                };
            });
    }
}
