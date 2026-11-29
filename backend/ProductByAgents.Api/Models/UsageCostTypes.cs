namespace ProductByAgents.Api.Models;

public static class UsageCostTypes
{
    public const string InitialGeneration = "InitialGeneration";

    public const string Discussion = "Discussion";

    public const string DocumentUpdate = "DocumentUpdate";

    public static readonly string[] All = [InitialGeneration, Discussion, DocumentUpdate];
}
