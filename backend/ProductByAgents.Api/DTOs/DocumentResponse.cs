namespace ProductByAgents.Api.DTOs;

public record DocumentResponse(
    int Id,
    int ProjectId,
    string? Overview,
    string? ProblemStatement,
    string? TargetUsers,
    string? InitialScope,
    string? UserFlow,
    string? Architecture,
    string? EdgeCases,
    string? NonFunctional,
    DateTime CreatedAt,
    DateTime UpdatedAt);
