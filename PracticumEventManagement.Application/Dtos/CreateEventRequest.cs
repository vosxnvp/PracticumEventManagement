using System.ComponentModel.DataAnnotations;

namespace PracticumEventManagement.Application.Dtos;

public class CreateEventRequest : IValidatableObject
{
    [Required]
    [MaxLength(200)]
    public string? Title { get; set; }

    [MaxLength(2000)]
    public string? Description { get; set; }

    [Required]
    public DateTime? StartAt { get; set; }

    [Required]
    public DateTime? EndAt { get; set; }

    [Required]
    public int? TotalSeats { get; set; }

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (StartAt.HasValue &&
            EndAt.HasValue &&
            EventTime.NormalizeToUtc(EndAt.Value) <= EventTime.NormalizeToUtc(StartAt.Value))
        {
            yield return new ValidationResult(
                "EndAt must be later than StartAt.",
                new[] { nameof(EndAt) });
        }
    }
}