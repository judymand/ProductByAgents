namespace ProductByAgents.Api.Models;

public class Decision
{
    public int Id { get; set; }

    public int ProjectId { get; set; }

    public Project Project { get; set; } = null!;

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Status { get; set; } = DecisionStatus.Proposed;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}

public static class DecisionStatus
{
    public const string Proposed = "Proposed";
    public const string Accepted = "Accepted";
    public const string Rejected = "Rejected";

    public static readonly string[] All = [Proposed, Accepted, Rejected];

    public static string? Canonical(string? status) => StatusValues.Canonical(status, All);

    public static string OrDefault(string? status) => Canonical(status) ?? Proposed;
}
