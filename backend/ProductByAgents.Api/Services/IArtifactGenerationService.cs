using ProductByAgents.Api.DTOs;

namespace ProductByAgents.Api.Services;

public interface IArtifactGenerationService
{
    Task<IReadOnlyList<UserStoryResponse>?> GenerateUserStoriesAsync(
        int projectId,
        CancellationToken cancellationToken,
        IGenerationLog? log = null);

    Task<IReadOnlyList<TaskResponse>?> GenerateTasksAsync(
        int projectId,
        CancellationToken cancellationToken,
        IGenerationLog? log = null);

    Task<IReadOnlyList<RiskResponse>?> GenerateRisksAsync(
        int projectId,
        CancellationToken cancellationToken,
        IGenerationLog? log = null);

    Task<IReadOnlyList<DecisionResponse>?> GenerateDecisionsAsync(
        int projectId,
        CancellationToken cancellationToken,
        IGenerationLog? log = null);

    Task<IReadOnlyList<OpenQuestionResponse>?> ResolveAnsweredQuestionsAsync(
        int projectId,
        CancellationToken cancellationToken,
        IGenerationLog? log = null);

    Task<IReadOnlyList<string>?> SyncSpecificationAsync(
        int projectId,
        CancellationToken cancellationToken,
        IGenerationLog? log = null);
}
