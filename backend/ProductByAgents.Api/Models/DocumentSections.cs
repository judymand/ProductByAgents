namespace ProductByAgents.Api.Models;

public static class DocumentSections
{
    public const string Overview = "Overview";
    public const string ProblemStatement = "ProblemStatement";
    public const string TargetUsers = "TargetUsers";
    public const string InitialScope = "InitialScope";
    public const string UserFlow = "UserFlow";
    public const string Architecture = "Architecture";
    public const string EdgeCases = "EdgeCases";
    public const string NonFunctional = "NonFunctional";

    public static readonly string[] All =
    [
        Overview,
        ProblemStatement,
        TargetUsers,
        InitialScope,
        UserFlow,
        Architecture,
        EdgeCases,
        NonFunctional
    ];
}
