using ProductByAgents.Api.DTOs;

namespace ProductByAgents.Api.Services;

public interface IUserStoryService
{
    Task<IReadOnlyList<UserStoryResponse>?> ListAsync(int projectId, CancellationToken cancellationToken);

    Task<EntityResult<UserStoryResponse>> GetAsync(int projectId, int id, CancellationToken cancellationToken);

    Task<EntityResult<UserStoryResponse>> CreateAsync(
        int projectId,
        UserStoryRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<UserStoryResponse>?> CreateManyAsync(
        int projectId,
        IReadOnlyList<UserStoryRequest> requests,
        CancellationToken cancellationToken);

    Task<EntityResult<UserStoryResponse>> UpdateAsync(
        int projectId,
        int id,
        UserStoryRequest request,
        CancellationToken cancellationToken);

    Task<EntityStatus> DeleteAsync(int projectId, int id, CancellationToken cancellationToken);
}
