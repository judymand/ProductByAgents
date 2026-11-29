using System.ComponentModel.DataAnnotations;
using ProductByAgents.Api.Models;

namespace ProductByAgents.Api.DTOs;

public class UserStoryRequest : IValidatableObject
{
    [Required]
    [StringLength(200)]
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? AcceptanceCriteria { get; set; }

    public string? Status { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Title))
        {
            yield return new ValidationResult("Title is required.", [nameof(Title)]);
        }

        if (!string.IsNullOrWhiteSpace(Status) && UserStoryStatus.Canonical(Status) is null)
        {
            yield return new ValidationResult(
                "Status must be Draft, Ready, Done, or Cancelled.",
                [nameof(Status)]);
        }
    }
}

public record UserStoryResponse(
    int Id,
    int ProjectId,
    string Title,
    string Description,
    string AcceptanceCriteria,
    string Status,
    DateTime CreatedAt,
    DateTime UpdatedAt);
