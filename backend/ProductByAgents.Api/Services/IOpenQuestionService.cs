using ProductByAgents.Api.DTOs;

namespace ProductByAgents.Api.Services;

public interface IOpenQuestionService
{
    Task<IReadOnlyList<OpenQuestionResponse>?> ListAsync(int projectId, CancellationToken cancellationToken);

    Task<IReadOnlyList<OpenQuestionResponse>> SyncAsync(
        int projectId,
        IReadOnlyList<OpenQuestionDraft> questions,
        CancellationToken cancellationToken);

    Task SetStatusAsync(int projectId, string question, string status, CancellationToken cancellationToken);
}
