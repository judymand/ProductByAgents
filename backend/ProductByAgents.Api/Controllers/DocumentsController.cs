using Microsoft.AspNetCore.Mvc;
using ProductByAgents.Api.DTOs;
using ProductByAgents.Api.Models;
using ProductByAgents.Api.Services;

namespace ProductByAgents.Api.Controllers;

[ApiController]
[Route("api/projects/{projectId:int}/document")]
public class DocumentsController(
    IDocumentService documents,
    IDocumentRefinementService refinement) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<DocumentResponse>> Get(int projectId, CancellationToken cancellationToken)
    {
        var document = await documents.GetByProjectIdAsync(projectId, cancellationToken);
        return document is null ? DocumentNotFound(projectId) : Ok(document);
    }

    [HttpGet("changes/latest")]
    public async Task<ActionResult<DocumentLatestChangesResponse>> GetLatestChanges(
        int projectId,
        CancellationToken cancellationToken)
    {
        var changes = await documents.GetLatestChangesAsync(projectId, cancellationToken);
        return changes is null ? DocumentNotFound(projectId) : Ok(changes);
    }

    [HttpPut]
    public async Task<ActionResult<DocumentResponse>> Upsert(
        int projectId,
        DocumentRequest request,
        CancellationToken cancellationToken)
    {
        var document = await documents.UpsertAsync(projectId, request, cancellationToken);
        return document is null ? ProjectNotFound(projectId) : Ok(document);
    }

    [HttpPatch("sections/{section}")]
    public async Task<ActionResult<DocumentResponse>> UpdateSection(
        int projectId,
        string section,
        UpdateDocumentSectionRequest request,
        CancellationToken cancellationToken)
    {
        if (!DocumentSections.All.Contains(section))
        {
            return Problem(
                title: "Unknown document section",
                detail: $"Section '{section}' is not a document field.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var document = await documents.UpdateSectionAsync(
            projectId,
            section,
            request.Value,
            request.ChangedBy,
            cancellationToken);

        return document is null ? ProjectNotFound(projectId) : Ok(document);
    }

    [HttpPost("generate")]
    public async Task<ActionResult<DocumentResponse>> Generate(int projectId, CancellationToken cancellationToken)
    {
        try
        {
            var result = await refinement.GenerateInitialAsync(projectId, cancellationToken);
            return result.Status switch
            {
                DocumentRefinementStatus.ProjectNotFound => ProjectNotFound(projectId),
                DocumentRefinementStatus.DocumentAlreadyExists => Problem(
                    title: "Specification already exists",
                    detail: "This project already has a specification.",
                    statusCode: StatusCodes.Status409Conflict),
                DocumentRefinementStatus.Ok when result.Document is not null => Ok(result.Document),
                _ => Problem(
                    title: "Specification was not created",
                    detail: "The specification could not be saved.",
                    statusCode: StatusCodes.Status500InternalServerError)
            };
        }
        catch (AgentsUnavailableException exception)
        {
            return AgentsProblem(exception);
        }
    }

    [HttpGet("open-question/session")]
    public ActionResult<DiscussionSessionResponse> GetDiscussionSession(int projectId)
    {
        return Ok(refinement.GetDiscussionSession(projectId));
    }

    [HttpPost("open-question/reply")]
    public async Task<ActionResult<DiscussOpenQuestionResponse>> ReplyToDiscussion(
        int projectId,
        ContinueDiscussionRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
        {
            return Problem(
                title: "Message is required",
                detail: "Enter an answer before sending.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            var result = await refinement.ReplyToDiscussionAsync(projectId, request.Message, cancellationToken);
            return result.Status switch
            {
                DocumentRefinementStatus.ProjectNotFound => ProjectNotFound(projectId),
                DocumentRefinementStatus.DocumentNotFound => DocumentNotFound(projectId),
                DocumentRefinementStatus.NoActiveDiscussion => Problem(
                    title: "No active discussion",
                    detail: "There is no discussion waiting for an answer.",
                    statusCode: StatusCodes.Status409Conflict),
                DocumentRefinementStatus.Ok when result.Discussion is not null => Ok(result.Discussion),
                _ => Problem(
                    title: "Discussion was not saved",
                    detail: "The specification could not be updated.",
                    statusCode: StatusCodes.Status500InternalServerError)
            };
        }
        catch (AgentsUnavailableException exception)
        {
            return AgentsProblem(exception);
        }
    }

    [HttpPost("open-question")]
    public async Task<ActionResult<DiscussOpenQuestionResponse>> DiscussOpenQuestion(
        int projectId,
        DiscussOpenQuestionRequest? request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await refinement.DiscussOpenQuestionAsync(projectId, request?.Question, cancellationToken);
            return result.Status switch
            {
                DocumentRefinementStatus.ProjectNotFound => ProjectNotFound(projectId),
                DocumentRefinementStatus.DocumentNotFound => DocumentNotFound(projectId),
                DocumentRefinementStatus.NoOpenQuestion => Problem(
                    title: "No open question",
                    detail: "This specification has no open question to discuss.",
                    statusCode: StatusCodes.Status400BadRequest),
                DocumentRefinementStatus.QuestionNotOpen => Problem(
                    title: "Question is not open",
                    detail: "That question is not in the open questions. Choose another one.",
                    statusCode: StatusCodes.Status400BadRequest),
                DocumentRefinementStatus.Ok when result.Discussion is not null => Ok(result.Discussion),
                _ => Problem(
                    title: "Discussion was not saved",
                    detail: "The specification could not be updated.",
                    statusCode: StatusCodes.Status500InternalServerError)
            };
        }
        catch (AgentsUnavailableException exception)
        {
            return AgentsProblem(exception);
        }
    }

    private ActionResult AgentsProblem(AgentsUnavailableException exception) =>
        Problem(
            title: exception.StatusCode == StatusCodes.Status503ServiceUnavailable
                ? "Agents service unavailable"
                : "Agents service error",
            detail: exception.Message,
            statusCode: exception.StatusCode);

    private ActionResult DocumentNotFound(int projectId) =>
        Problem(
            title: "Document not found",
            detail: $"No document exists for project {projectId}.",
            statusCode: StatusCodes.Status404NotFound);

    private ActionResult ProjectNotFound(int projectId) =>
        Problem(
            title: "Project not found",
            detail: $"Project {projectId} was not found.",
            statusCode: StatusCodes.Status404NotFound);
}
