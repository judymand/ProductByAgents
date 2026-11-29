using Microsoft.AspNetCore.Mvc;
using ProductByAgents.Api.DTOs;
using ProductByAgents.Api.Models;
using ProductByAgents.Api.Services;

namespace ProductByAgents.Api.Controllers;

[ApiController]
[Route("api/projects")]
public class ProjectsController(
    IProjectService projects,
    IAgentClient agents,
    IUsageCostService usageCosts,
    IProjectGenerationPipeline generation,
    IAgentConversationService conversations) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProjectResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var result = await projects.GetAllAsync(cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProjectResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var project = await projects.GetByIdAsync(id, cancellationToken);
        return project is null ? ProjectNotFound(id) : Ok(project);
    }

    [HttpPost]
    public async Task<ActionResult<ProjectCreatedResponse>> Create(ProjectRequest request, CancellationToken cancellationToken)
    {
        var project = await projects.CreateAsync(request, cancellationToken);
        generation.Start(project.Id);

        return CreatedAtAction(
            nameof(GetById),
            new { id = project.Id },
            new ProjectCreatedResponse(
                project.Id,
                project.Name,
                project.Description,
                project.CreatedAt,
                project.UpdatedAt,
                true));
    }

    [HttpGet("{id:int}/generation")]
    public ActionResult<ProjectGenerationStatus> GenerationStatus(int id)
    {
        var status = generation.GetStatus(id);
        return status is null
            ? Problem(
                title: "Generation status not found",
                detail: $"Project {id} has no generation in progress.",
                statusCode: StatusCodes.Status404NotFound)
            : Ok(status);
    }

    [HttpGet("{id:int}/conversations")]
    public async Task<ActionResult<IReadOnlyList<AgentConversationResponse>>> Conversations(
        int id,
        CancellationToken cancellationToken)
    {
        var project = await projects.GetByIdAsync(id, cancellationToken);
        if (project is null)
        {
            return ProjectNotFound(id);
        }

        return Ok(await conversations.ListAsync(id, cancellationToken));
    }

    [HttpGet("{id:int}/costs")]
    public async Task<ActionResult<ProjectCostsResponse>> Costs(int id, CancellationToken cancellationToken)
    {
        var costs = await usageCosts.ListAsync(id, cancellationToken);
        return costs is null ? ProjectNotFound(id) : Ok(costs);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ProjectResponse>> Update(int id, ProjectRequest request, CancellationToken cancellationToken)
    {
        var project = await projects.UpdateAsync(id, request, cancellationToken);
        return project is null ? ProjectNotFound(id) : Ok(project);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var deleted = await projects.DeleteAsync(id, cancellationToken);
        return deleted ? NoContent() : ProjectNotFound(id);
    }

    [HttpPost("{id:int}/discuss")]
    public async Task<ActionResult<DiscussResponse>> Discuss(
        int id,
        DiscussRequest request,
        CancellationToken cancellationToken)
    {
        var project = await projects.GetByIdAsync(id, cancellationToken);
        if (project is null)
        {
            return ProjectNotFound(id);
        }

        try
        {
            var response = await agents.DiscussAsync(id, request.Message.Trim(), cancellationToken);
            await usageCosts.RecordAsync(
                id,
                UsageCostTypes.Discussion,
                "Product agent reply",
                response.Usage.InputTokens,
                response.Usage.OutputTokens,
                cancellationToken);
            return Ok(response.Response);
        }
        catch (AgentsUnavailableException exception)
        {
            return Problem(
                title: exception.StatusCode == StatusCodes.Status503ServiceUnavailable
                    ? "Agents service unavailable"
                    : "Agents service error",
                detail: exception.Message,
                statusCode: exception.StatusCode);
        }
    }

    private ActionResult ProjectNotFound(int id) =>
        Problem(
            title: "Project not found",
            detail: $"Project {id} was not found.",
            statusCode: StatusCodes.Status404NotFound);
}
