namespace ProductByAgents.Api.DTOs;

public record ProjectCreatedResponse(
    int Id,
    string Name,
    string Description,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    bool SpecificationCreated);
