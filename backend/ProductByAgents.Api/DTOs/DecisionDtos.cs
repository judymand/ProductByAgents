using System.ComponentModel.DataAnnotations;
using ProductByAgents.Api.Models;

namespace ProductByAgents.Api.DTOs;

public class DecisionRequest : IValidatableObject
{
    [Required]
    [StringLength(200)]
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? Status { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Title))
        {
            yield return new ValidationResult("Title is required.", [nameof(Title)]);
        }

        if (!string.IsNullOrWhiteSpace(Status) && DecisionStatus.Canonical(Status) is null)
        {
            yield return new ValidationResult(
                "Status must be Proposed, Accepted, or Rejected.",
                [nameof(Status)]);
        }
    }
}

public record DecisionResponse(
    int Id,
    int ProjectId,
    string Title,
    string Description,
    string Status,
    DateTime CreatedAt,
    DateTime UpdatedAt);
