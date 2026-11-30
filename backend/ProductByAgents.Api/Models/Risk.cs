namespace ProductByAgents.Api.Models;

public class Risk
{
    public int Id { get; set; }

    public int ProjectId { get; set; }

    public Project Project { get; set; } = null!;

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Impact { get; set; } = string.Empty;

    public string Severity { get; set; } = RiskSeverity.Low;

    public string Mitigation { get; set; } = string.Empty;

    public string Status { get; set; } = RiskStatus.Open;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}

public static class RiskSeverity
{
    public const string Low = "Low";
    public const string Medium = "Medium";
    public const string High = "High";

    public static readonly string[] All = [Low, Medium, High];

    public static string? Canonical(string? severity) => StatusValues.Canonical(severity, All);

    public static string OrDefault(string? severity) => Canonical(severity) ?? Low;
}

public static class RiskStatus
{
    public const string Open = "Open";
    public const string Mitigated = "Mitigated";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All = [Open, Mitigated, Cancelled];

    public static string? Canonical(string? status) => StatusValues.Canonical(status, All);

    public static string OrDefault(string? status) => Canonical(status) ?? Open;
}
