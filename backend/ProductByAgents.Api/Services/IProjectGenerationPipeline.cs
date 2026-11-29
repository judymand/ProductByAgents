using ProductByAgents.Api.DTOs;

namespace ProductByAgents.Api.Services;

public interface IProjectGenerationPipeline
{
    void Start(int projectId);

    void CompleteWithSpecificationFailure(int projectId);

    ProjectGenerationStatus? GetStatus(int projectId);
}
