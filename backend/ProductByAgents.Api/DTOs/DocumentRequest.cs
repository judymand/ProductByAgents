namespace ProductByAgents.Api.DTOs;

public class DocumentRequest
{
    public string? Overview { get; set; }

    public string? ProblemStatement { get; set; }

    public string? TargetUsers { get; set; }

    public string? InitialScope { get; set; }

    public string? UserFlow { get; set; }

    public string? Architecture { get; set; }

    public string? EdgeCases { get; set; }

    public string? NonFunctional { get; set; }

    public string? ChangedBy { get; set; }
}
