using System.ComponentModel.DataAnnotations;
using ProductByAgents.Api.Models;

namespace ProductByAgents.Api.DTOs;

public class RiskRequest : IValidatableObject
{
    [Required]
    [StringLength(200)]
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? Impact { get; set; }

    public string? Severity { get; set; }

    public string? Mitigation { get; set; }

    public string? Status { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Title))
        {
            yield return new ValidationResult("Title is required.", [nameof(Title)]);
        }

        if (!string.IsNullOrWhiteSpace(Severity) && RiskSeverity.Canonical(Severity) is null)
        {
            yield return new ValidationResult(
                "Severity must be Low, Medium, or High.",
                [nameof(Severity)]);
        }

        if (!string.IsNullOrWhiteSpace(Status) && RiskStatus.Canonical(Status) is null)
        {
            yield return new ValidationResult(
                "Status must be Open, Mitigated, or Cancelled.",
                [nameof(Status)]);
        }
    }
}

public record RiskResponse(
    int Id,
    int ProjectId,
    string Title,
    string Description,
    string Impact,
    string Severity,
    string Mitigation,
    string Status,
    DateTime CreatedAt,
    DateTime UpdatedAt);
