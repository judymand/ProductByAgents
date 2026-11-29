namespace ProductByAgents.Api.Models;

public class UserStory
{
    public int Id { get; set; }

    public int ProjectId { get; set; }

    public Project Project { get; set; } = null!;

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string AcceptanceCriteria { get; set; } = string.Empty;

    public string Status { get; set; } = UserStoryStatus.Draft;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public ICollection<ProjectTask> Tasks { get; set; } = new List<ProjectTask>();
}

public static class UserStoryStatus
{
    public const string Draft = "Draft";
    public const string Ready = "Ready";
    public const string Done = "Done";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All = [Draft, Ready, Done, Cancelled];

    public static string? Canonical(string? status) => StatusValues.Canonical(status, All);

    public static string OrDefault(string? status) => Canonical(status) ?? Draft;
}
