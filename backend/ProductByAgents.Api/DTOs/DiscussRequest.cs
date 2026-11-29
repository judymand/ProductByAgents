using System.ComponentModel.DataAnnotations;

namespace ProductByAgents.Api.DTOs;

public class DiscussRequest : IValidatableObject
{
    [Required]
    [StringLength(8000)]
    public string Message { get; set; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Message))
        {
            yield return new ValidationResult("Message is required.", [nameof(Message)]);
        }
    }
}
