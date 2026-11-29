namespace ProductByAgents.Api.Models;

public class OpenQuestion
{
    public int Id { get; set; }

    public int ProjectId { get; set; }

    public Project Project { get; set; } = null!;

    public string Question { get; set; } = string.Empty;

    public string Status { get; set; } = OpenQuestionStatus.New;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}

public static class OpenQuestionStatus
{
    public const string New = "new";
    public const string Discussed = "discussed";
    public const string NeedsInput = "needs_input";
    public const string Resolved = "resolved";

    public static bool IsKnown(string? status) =>
        status is New or Discussed or NeedsInput or Resolved;

    public static string Normalize(string? status)
    {
        var value = (status ?? string.Empty).Trim().ToLowerInvariant().Replace(' ', '_');
        if (value == "needsinput")
        {
            value = NeedsInput;
        }

        return IsKnown(value) ? value : New;
    }
}
