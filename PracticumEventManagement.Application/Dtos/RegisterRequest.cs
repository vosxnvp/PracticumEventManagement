using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using PracticumEventManagement.Domain.Enums;

namespace PracticumEventManagement.Application.Dtos;

public sealed class RegisterRequest
{
    [Required]
    public string? Login { get; init; }

    [Required]
    public string? Password { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter<UserRole>))]
    public UserRole Role { get; init; } = UserRole.User;
}
