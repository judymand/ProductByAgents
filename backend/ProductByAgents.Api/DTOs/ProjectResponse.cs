namespace ProductByAgents.Api.DTOs;

public record ProjectResponse(
    int Id,
    string Name,
    string Description,
    DateTime CreatedAt,
    DateTime UpdatedAt);
