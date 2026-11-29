using Microsoft.AspNetCore.Mvc;
using ProductByAgents.Api.DTOs;
using ProductByAgents.Api.Services;

namespace ProductByAgents.Api.Controllers;

[ApiController]
[Route("api/projects/{projectId:int}/open-questions")]
public class OpenQuestionsController(
    IOpenQuestionService questions,
    IArtifactGenerationService artifacts) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OpenQuestionResponse>>> Get(
        int projectId,
        CancellationToken cancellationToken)
    {
        var list = await questions.ListAsync(projectId, cancellationToken);
        if (list is null)
        {
            return ProjectNotFound(projectId);
        }

        return Ok(list);
    }

    [HttpPost("reconcile")]
    public async Task<ActionResult<IReadOnlyList<OpenQuestionResponse>>> Reconcile(
        int projectId,
        CancellationToken cancellationToken)
    {
        try
        {
            var list = await artifacts.ResolveAnsweredQuestionsAsync(projectId, cancellationToken);
            return list is null ? ProjectNotFound(projectId) : Ok(list);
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

    private ActionResult ProjectNotFound(int projectId) =>
        Problem(
            title: "Project not found",
            detail: $"Project {projectId} was not found.",
            statusCode: StatusCodes.Status404NotFound);
}
