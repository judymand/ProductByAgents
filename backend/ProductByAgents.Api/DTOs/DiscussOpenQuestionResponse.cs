namespace ProductByAgents.Api.DTOs;

public record DiscussOpenQuestionResponse(
    string Question,
    int Rounds,
    string StoppedBecause,
    bool WaitingForUser,
    IReadOnlyList<DiscussResponse> Messages,
    DocumentResponse Document,
    IReadOnlyList<OpenQuestionResponse> OpenQuestions,
    decimal? DiscussionCost);

public record DiscussionSessionResponse(
    string Question,
    bool WaitingForUser,
    IReadOnlyList<DiscussResponse> Messages);
