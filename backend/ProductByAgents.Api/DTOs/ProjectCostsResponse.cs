namespace ProductByAgents.Api.DTOs;

public record UsageCostResponse(
    int Id,
    int ProjectId,
    string Type,
    string Description,
    int InputTokens,
    int OutputTokens,
    decimal Cost,
    DateTime CreatedAt);

public record ProjectCostsResponse(
    IReadOnlyList<UsageCostResponse> Costs,
    decimal Total);
