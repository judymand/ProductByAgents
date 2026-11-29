using System.ComponentModel.DataAnnotations;
using ProductByAgents.Api.Models;

namespace ProductByAgents.Api.DTOs;

public class TaskRequest : IValidatableObject
{
    [Required]
    [StringLength(200)]
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? Status { get; set; }

    public decimal? Estimate { get; set; }

    public int? UserStoryId { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Title))
        {
            yield return new ValidationResult("Title is required.", [nameof(Title)]);
        }

        if (!string.IsNullOrWhiteSpace(Status) && ProjectTaskStatus.Canonical(Status) is null)
        {
            yield return new ValidationResult(
                "Status must be Todo, InProgress, Done, or Cancelled.",
                [nameof(Status)]);
        }

        if (Estimate is < 0)
        {
            yield return new ValidationResult("Estimate must be zero or greater.", [nameof(Estimate)]);
        }

        if (UserStoryId is <= 0)
        {
            yield return new ValidationResult("UserStoryId must be a positive id.", [nameof(UserStoryId)]);
        }
    }
}

public record TaskResponse(
    int Id,
    int ProjectId,
    int? UserStoryId,
    string Title,
    string Description,
    string Status,
    decimal? Estimate,
    DateTime CreatedAt,
    DateTime UpdatedAt);
