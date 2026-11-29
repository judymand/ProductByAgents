namespace ProductByAgents.Api.Models;

public class ProjectTask
{
    public int Id { get; set; }

    public int ProjectId { get; set; }

    public Project Project { get; set; } = null!;

    public int? UserStoryId { get; set; }

    public UserStory? UserStory { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Status { get; set; } = ProjectTaskStatus.Todo;

    public decimal? Estimate { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}

public static class ProjectTaskStatus
{
    public const string Todo = "Todo";
    public const string InProgress = "InProgress";
    public const string Done = "Done";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All = [Todo, InProgress, Done, Cancelled];

    public static string? Canonical(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return null;
        }

        var compact = status.Trim().Replace(" ", "", StringComparison.Ordinal).Replace("_", "", StringComparison.Ordinal);
        if (compact.Equals("inprogress", StringComparison.OrdinalIgnoreCase))
        {
            return InProgress;
        }

        return StatusValues.Canonical(status, All);
    }

    public static string OrDefault(string? status) => Canonical(status) ?? Todo;
}
