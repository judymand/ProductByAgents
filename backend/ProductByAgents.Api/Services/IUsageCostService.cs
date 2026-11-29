using ProductByAgents.Api.DTOs;

namespace ProductByAgents.Api.Services;

public interface IUsageCostService
{
    Task<decimal> RecordAsync(
        int projectId,
        string type,
        string description,
        int inputTokens,
        int outputTokens,
        CancellationToken cancellationToken);

    Task<ProjectCostsResponse?> ListAsync(int projectId, CancellationToken cancellationToken);
}
