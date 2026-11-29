namespace ProductByAgents.Api.Models;

public class UsageCost
{
    public int Id { get; set; }

    public int ProjectId { get; set; }

    public string Type { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public int InputTokens { get; set; }

    public int OutputTokens { get; set; }

    public decimal Cost { get; set; }

    public DateTime CreatedAt { get; set; }

    public Project? Project { get; set; }
}
