using System.ComponentModel.DataAnnotations;

namespace PracticumEventManagement.Application.Dtos;

public sealed class LoginRequest
{
    [Required]
    public string? Login { get; init; }

    [Required]
    public string? Password { get; init; }
}
