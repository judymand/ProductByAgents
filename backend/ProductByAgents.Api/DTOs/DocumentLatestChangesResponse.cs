namespace ProductByAgents.Api.DTOs;

public record DocumentLatestChangesResponse(
    int DocumentId,
    DateTime? ChangedAt,
    string? ChangedBy,
    IReadOnlyList<DocumentSectionChangeResponse> Sections);

public record DocumentSectionChangeResponse(
    string Section,
    string? OldValue,
    string? NewValue);
