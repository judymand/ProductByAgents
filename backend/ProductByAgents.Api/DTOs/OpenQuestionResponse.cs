namespace ProductByAgents.Api.DTOs;

public record OpenQuestionResponse(
    int Id,
    int ProjectId,
    string Question,
    string Status,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record OpenQuestionDraft(string Question, string Status);
