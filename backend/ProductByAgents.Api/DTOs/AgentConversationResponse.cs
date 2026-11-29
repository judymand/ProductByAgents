namespace ProductByAgents.Api.DTOs;

public record AgentConversationMessageResponse(
    int Id,
    string Author,
    string Role,
    string Body,
    DateTime CreatedAt);

public record AgentConversationResponse(
    int Id,
    string Key,
    string Topic,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyList<AgentConversationMessageResponse> Messages);
