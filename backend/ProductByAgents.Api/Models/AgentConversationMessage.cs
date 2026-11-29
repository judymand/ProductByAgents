namespace ProductByAgents.Api.Models;

public class AgentConversationMessage
{
    public int Id { get; set; }

    public int ConversationId { get; set; }

    public string Author { get; set; } = string.Empty;

    public string Role { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public AgentConversation? Conversation { get; set; }
}
