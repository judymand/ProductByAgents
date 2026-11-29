using ProductByAgents.Api.DTOs;

namespace ProductByAgents.Api.Services;

public interface IProjectService
{
    Task<IReadOnlyList<ProjectResponse>> GetAllAsync(CancellationToken cancellationToken);

    Task<ProjectResponse?> GetByIdAsync(int id, CancellationToken cancellationToken);

    Task<ProjectResponse> CreateAsync(ProjectRequest request, CancellationToken cancellationToken);

    Task<ProjectResponse?> UpdateAsync(int id, ProjectRequest request, CancellationToken cancellationToken);

    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken);
}
