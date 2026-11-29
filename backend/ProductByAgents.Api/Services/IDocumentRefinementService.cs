using ProductByAgents.Api.DTOs;

namespace ProductByAgents.Api.Services;

public interface IDocumentRefinementService
{
    Task<GenerateDocumentResult> GenerateInitialAsync(
        int projectId,
        CancellationToken cancellationToken,
        IGenerationLog? log = null);

    Task<DiscussOpenQuestionResult> DiscussOpenQuestionAsync(
        int projectId,
        string? question,
        CancellationToken cancellationToken);

    Task<DiscussOpenQuestionResult> ReplyToDiscussionAsync(
        int projectId,
        string message,
        CancellationToken cancellationToken);

    DiscussionSessionResponse GetDiscussionSession(int projectId);
}

public enum DocumentRefinementStatus
{
    Ok,
    ProjectNotFound,
    DocumentNotFound,
    DocumentAlreadyExists,
    NoOpenQuestion,
    QuestionNotOpen,
    NoActiveDiscussion
}

public record GenerateDocumentResult(DocumentRefinementStatus Status, DocumentResponse? Document);

public record DiscussOpenQuestionResult(
    DocumentRefinementStatus Status,
    DiscussOpenQuestionResponse? Discussion);
