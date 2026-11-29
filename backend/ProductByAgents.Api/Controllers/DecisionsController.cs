using Microsoft.AspNetCore.Mvc;
using ProductByAgents.Api.DTOs;
using ProductByAgents.Api.Services;

namespace ProductByAgents.Api.Controllers;

[ApiController]
[Route("api/projects/{projectId:int}/decisions")]
public class DecisionsController(
    IDecisionService decisions,
    IArtifactGenerationService artifacts) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DecisionResponse>>> List(
        int projectId,
        CancellationToken cancellationToken)
    {
        var list = await decisions.ListAsync(projectId, cancellationToken);
        return list is null ? ProjectNotFound(projectId) : Ok(list);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<DecisionResponse>> GetById(
        int projectId,
        int id,
        CancellationToken cancellationToken)
    {
        var result = await decisions.GetAsync(projectId, id, cancellationToken);
        return result.Status == EntityStatus.Ok
            ? Ok(result.Value)
            : Failure(result.Status, projectId, id);
    }

    [HttpPost]
    public async Task<ActionResult<DecisionResponse>> Create(
        int projectId,
        DecisionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await decisions.CreateAsync(projectId, request, cancellationToken);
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
    public async Task<ActionResult<IReadOnlyList<DecisionResponse>>> Generate(
        int projectId,
        CancellationToken cancellationToken)
    {
        try
        {
            var created = await artifacts.GenerateDecisionsAsync(projectId, cancellationToken);
            return created is null ? ProjectNotFound(projectId) : Ok(created);
        }
        catch (AgentsUnavailableException exception)
        {
            return AgentsProblem(exception);
        }
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<DecisionResponse>> Update(
        int projectId,
        int id,
        DecisionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await decisions.UpdateAsync(projectId, id, request, cancellationToken);
        return result.Status == EntityStatus.Ok
            ? Ok(result.Value)
            : Failure(result.Status, projectId, id);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int projectId, int id, CancellationToken cancellationToken)
    {
        var status = await decisions.DeleteAsync(projectId, id, cancellationToken);
        return status == EntityStatus.Ok ? NoContent() : Failure(status, projectId, id);
    }

    private ActionResult Failure(EntityStatus status, int projectId, int? id) =>
        status switch
        {
            EntityStatus.ProjectNotFound => ProjectNotFound(projectId),
            _ => Problem(
                title: "Decision not found",
                detail: $"Decision {id} was not found for project {projectId}.",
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
