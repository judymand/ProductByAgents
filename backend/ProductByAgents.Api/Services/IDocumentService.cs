using ProductByAgents.Api.DTOs;

namespace ProductByAgents.Api.Services;

public interface IDocumentService
{
    Task<DocumentResponse?> GetByProjectIdAsync(int projectId, CancellationToken cancellationToken);

    Task<DocumentResponse?> UpsertAsync(int projectId, DocumentRequest request, CancellationToken cancellationToken);

    Task<DocumentResponse?> UpdateSectionAsync(
        int projectId,
        string section,
        string? value,
        string? changedBy,
        CancellationToken cancellationToken);

    Task<DocumentLatestChangesResponse?> GetLatestChangesAsync(int projectId, CancellationToken cancellationToken);
}
