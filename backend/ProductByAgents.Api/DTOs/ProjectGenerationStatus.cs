namespace ProductByAgents.Api.DTOs;

public static class ProjectGenerationSteps
{
    public const string Specification = "specification";
    public const string UserStories = "user-stories";
    public const string Tasks = "tasks";
    public const string Risks = "risks";
    public const string Decisions = "decisions";
    public const string OpenQuestions = "open-questions";
    public const string SpecificationSync = "specification-sync";
    public const string Complete = "complete";
}

public record GenerationEvent(string Step, string Phase, string Actor, string Message);

public record ProjectGenerationStatus(
    string Step,
    string Phase,
    bool Finished,
    IReadOnlyList<string> Errors,
    IReadOnlyList<GenerationEvent> Events);
