namespace ProductByAgents.Api.Models;

public class Document
{
    public int Id { get; set; }

    public int ProjectId { get; set; }

    public Project Project { get; set; } = null!;

    public string? Overview { get; set; }

    public string? ProblemStatement { get; set; }

    public string? TargetUsers { get; set; }

    public string? InitialScope { get; set; }

    public string? UserFlow { get; set; }

    public string? Architecture { get; set; }

    public string? EdgeCases { get; set; }

    public string? NonFunctional { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public ICollection<DocumentChange> Changes { get; set; } = new List<DocumentChange>();
}
