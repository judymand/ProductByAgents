using ProductByAgents.Api.DTOs;

namespace ProductByAgents.Api.Services;

public interface IDecisionService
{
    Task<IReadOnlyList<DecisionResponse>?> ListAsync(int projectId, CancellationToken cancellationToken);

    Task<EntityResult<DecisionResponse>> GetAsync(int projectId, int id, CancellationToken cancellationToken);

    Task<EntityResult<DecisionResponse>> CreateAsync(
        int projectId,
        DecisionRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<DecisionResponse>?> CreateManyAsync(
        int projectId,
        IReadOnlyList<DecisionRequest> requests,
        CancellationToken cancellationToken);

    Task<EntityResult<DecisionResponse>> UpdateAsync(
        int projectId,
        int id,
        DecisionRequest request,
        CancellationToken cancellationToken);

    Task<EntityStatus> DeleteAsync(int projectId, int id, CancellationToken cancellationToken);
}
