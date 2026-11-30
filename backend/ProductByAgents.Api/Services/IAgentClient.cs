using ProductByAgents.Api.DTOs;

namespace ProductByAgents.Api.Services;

public interface IAgentClient
{
    Task<AgentReply> DiscussAsync(int projectId, string message, CancellationToken cancellationToken);

    Task<SpecificationAlignment> SyncSpecificationAsync(
        string message,
        string? context,
        CancellationToken cancellationToken);

    Task<GeneratedSpecification> GenerateInitialSpecificationAsync(
        string name,
        string? description,
        string? review,
        string? previous,
        CancellationToken cancellationToken);

    Task<AgentReply> ReviewAsync(
        string reviewType,
        string message,
        string? context,
        CancellationToken cancellationToken);

    Task<AgentGenerationResult<GeneratedRisk>> GenerateRisksAsync(
        string message,
        string? context,
        string? review,
        CancellationToken cancellationToken);

    Task<AgentGenerationResult<GeneratedDecision>> GenerateDecisionsAsync(
        string message,
        string? context,
        string? review,
        CancellationToken cancellationToken);

    Task<AgentGenerationResult<string>> ResolveOpenQuestionsAsync(
        string message,
        string? context,
        CancellationToken cancellationToken);

    Task<AgentGenerationResult<GeneratedUserStory>> GenerateUserStoriesAsync(
        string message,
        string? context,
        string? review,
        CancellationToken cancellationToken);

    Task<AgentGenerationResult<GeneratedTask>> GenerateTasksAsync(
        string message,
        string? context,
        string? review,
        CancellationToken cancellationToken);

    Task<OpenQuestionAgentResult> DiscussOpenQuestionAsync(
        int projectId,
        string question,
        DocumentRequest document,
        IReadOnlyList<OpenQuestionDraft> openQuestions,
        IReadOnlyList<DiscussionTurnRecord> transcript,
        string? userMessage,
        IReadOnlyList<string> raisedQuestions,
        CancellationToken cancellationToken);
}

public record LlmUsage(int InputTokens, int OutputTokens);

public record AgentReply(DiscussResponse Response, LlmUsage Usage);

public record AgentGenerationResult<T>(IReadOnlyList<T> Items, LlmUsage Usage);

public record GeneratedRisk(string Title, string Description, string Impact, string Severity, string Mitigation);

public record GeneratedDecision(string Title, string Description, string Status);

public record GeneratedUserStory(string Title, string Description, string AcceptanceCriteria);

public record GeneratedTask(string Title, string Description, decimal Estimate, string UserStoryTitle);

public record DiscussionTurnRecord(string Agent, string Role, string Message, string Decision);

public record SpecificationAlignment(
    string? InitialScope,
    string? UserFlow,
    string? Architecture,
    string? EdgeCases,
    LlmUsage Usage);

public record GeneratedSpecification(
    DocumentRequest Document,
    IReadOnlyList<OpenQuestionDraft> OpenQuestions,
    LlmUsage Usage);

public record OpenQuestionAgentResult(
    string Question,
    int Rounds,
    string StoppedBecause,
    string Summary,
    bool WaitingForUser,
    IReadOnlyList<DiscussionTurnRecord> Turns,
    IReadOnlyList<string> RaisedQuestions,
    DocumentRequest Document,
    IReadOnlyList<OpenQuestionDraft> OpenQuestions,
    LlmUsage DiscussionUsage,
    LlmUsage DocumentUpdateUsage,
    bool AppliedDespiteReview);
