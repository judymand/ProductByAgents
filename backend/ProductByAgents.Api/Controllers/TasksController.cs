using Microsoft.AspNetCore.Mvc;
using ProductByAgents.Api.DTOs;
using ProductByAgents.Api.Services;

namespace ProductByAgents.Api.Controllers;

[ApiController]
[Route("api/projects/{projectId:int}/tasks")]
public class TasksController(
    IProjectTaskService tasks,
    IArtifactGenerationService artifacts) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TaskResponse>>> List(
        int projectId,
        CancellationToken cancellationToken)
    {
        var list = await tasks.ListAsync(projectId, cancellationToken);
        return list is null ? ProjectNotFound(projectId) : Ok(list);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TaskResponse>> GetById(
        int projectId,
        int id,
        CancellationToken cancellationToken)
    {
        var result = await tasks.GetAsync(projectId, id, cancellationToken);
        return result.Status == EntityStatus.Ok
            ? Ok(result.Value)
            : Failure(result.Status, projectId, id);
    }

    [HttpPost]
    public async Task<ActionResult<TaskResponse>> Create(
        int projectId,
        TaskRequest request,
        CancellationToken cancellationToken)
    {
        var result = await tasks.CreateAsync(projectId, request, cancellationToken);
        if (result.Status != EntityStatus.Ok)
        {
            return Failure(result.Status, projectId, null);
        }

        return CreatedAtAction(
            nameof(GetById),
            new { projectId, id = result.Value!.Id },
            result.Value);
    }

    [HttpPost("generate")]
    public async Task<ActionResult<IReadOnlyList<TaskResponse>>> Generate(
        int projectId,
        CancellationToken cancellationToken)
    {
        try
        {
            var created = await artifacts.GenerateTasksAsync(projectId, cancellationToken);
            return created is null ? ProjectNotFound(projectId) : Ok(created);
        }
        catch (AgentsUnavailableException exception)
        {
            return AgentsProblem(exception);
        }
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<TaskResponse>> Update(
        int projectId,
        int id,
        TaskRequest request,
        CancellationToken cancellationToken)
    {
        var result = await tasks.UpdateAsync(projectId, id, request, cancellationToken);
        return result.Status == EntityStatus.Ok
            ? Ok(result.Value)
            : Failure(result.Status, projectId, id);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int projectId, int id, CancellationToken cancellationToken)
    {
        var status = await tasks.DeleteAsync(projectId, id, cancellationToken);
        return status == EntityStatus.Ok ? NoContent() : Failure(status, projectId, id);
    }

    private ActionResult Failure(EntityStatus status, int projectId, int? id) =>
        status switch
        {
            EntityStatus.ProjectNotFound => ProjectNotFound(projectId),
            EntityStatus.InvalidUserStory => Problem(
                title: "User story not found",
                detail: $"The user story does not belong to project {projectId}.",
                statusCode: StatusCodes.Status400BadRequest),
            _ => Problem(
                title: "Task not found",
                detail: $"Task {id} was not found for project {projectId}.",
                statusCode: StatusCodes.Status404NotFound)
        };

    private ActionResult AgentsProblem(AgentsUnavailableException exception) =>
        Problem(
            title: exception.StatusCode == StatusCodes.Status503ServiceUnavailable
                ? "Agents service unavailable"
                : "Agents service error",
            detail: exception.Message,
            statusCode: exception.StatusCode);

    private ActionResult ProjectNotFound(int projectId) =>
        Problem(
            title: "Project not found",
            detail: $"Project {projectId} was not found.",
            statusCode: StatusCodes.Status404NotFound);
}
