namespace ProductByAgents.Api.Models;

public class AgentConversation
{
    public int Id { get; set; }

    public int ProjectId { get; set; }

    public string Key { get; set; } = string.Empty;

    public string Topic { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public Project? Project { get; set; }

    public ICollection<AgentConversationMessage> Messages { get; set; } = new List<AgentConversationMessage>();
}
