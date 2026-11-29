using ProductByAgents.Api.DTOs;

namespace ProductByAgents.Api.Services;

public interface IRiskService
{
    Task<IReadOnlyList<RiskResponse>?> ListAsync(int projectId, CancellationToken cancellationToken);

    Task<EntityResult<RiskResponse>> GetAsync(int projectId, int id, CancellationToken cancellationToken);

    Task<EntityResult<RiskResponse>> CreateAsync(
        int projectId,
        RiskRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<RiskResponse>?> CreateManyAsync(
        int projectId,
        IReadOnlyList<RiskRequest> requests,
        CancellationToken cancellationToken);

    Task<EntityResult<RiskResponse>> UpdateAsync(
        int projectId,
        int id,
        RiskRequest request,
        CancellationToken cancellationToken);

    Task<EntityStatus> DeleteAsync(int projectId, int id, CancellationToken cancellationToken);
}
