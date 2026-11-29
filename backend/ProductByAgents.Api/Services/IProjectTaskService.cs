using ProductByAgents.Api.DTOs;

namespace ProductByAgents.Api.Services;

public interface IProjectTaskService
{
    Task<IReadOnlyList<TaskResponse>?> ListAsync(int projectId, CancellationToken cancellationToken);

    Task<EntityResult<TaskResponse>> GetAsync(int projectId, int id, CancellationToken cancellationToken);

    Task<EntityResult<TaskResponse>> CreateAsync(
        int projectId,
        TaskRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<TaskResponse>?> CreateManyAsync(
        int projectId,
        IReadOnlyList<TaskRequest> requests,
        CancellationToken cancellationToken);

    Task<EntityResult<TaskResponse>> UpdateAsync(
        int projectId,
        int id,
        TaskRequest request,
        CancellationToken cancellationToken);

    Task<EntityStatus> DeleteAsync(int projectId, int id, CancellationToken cancellationToken);
}
