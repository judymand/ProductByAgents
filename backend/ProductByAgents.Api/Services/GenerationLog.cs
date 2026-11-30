using System.Text;
using ProductByAgents.Api.DTOs;

namespace ProductByAgents.Api.Services;

public interface IGenerationLog
{
    void Report(string step, string phase, string actor, string message);

    void AddError(string error);
}

public static class GenerationPhases
{
    public const string Drafting = "drafting";
    public const string Reviewing = "reviewing";
    public const string Revising = "revising";
    public const string Saved = "saved";
}

public static class ReviewOutcome
{
    public static bool IsApproved(string? comments)
    {
        if (string.IsNullOrWhiteSpace(comments))
        {
            return false;
        }

        var cleaned = comments.Trim().Trim('`', '*', '_').Trim().TrimEnd('.').Trim();
        return cleaned.Equals("Approved", StringComparison.OrdinalIgnoreCase);
    }

    public static string WithDraft(string? context, string draft)
    {
        var previous = $"Previous draft:\n{draft.Trim()}";
        return string.IsNullOrWhiteSpace(context) ? previous : $"{context.Trim()}\n\n{previous}";
    }

    public static string RenderDocument(DocumentRequest document, IReadOnlyList<OpenQuestionDraft> questions)
    {
        var text = new StringBuilder();
        Append(text, "Overview", document.Overview);
        Append(text, "Problem statement", document.ProblemStatement);
        Append(text, "Target users", document.TargetUsers);
        Append(text, "Initial scope", document.InitialScope);
        Append(text, "User flow", document.UserFlow);
        Append(text, "Architecture", document.Architecture);
        Append(text, "Edge cases", document.EdgeCases);
        Append(text, "Non-functional", document.NonFunctional);
        text.AppendLine("Open questions:");
        if (questions.Count == 0)
        {
            text.AppendLine("(none)");
        }
        else
        {
            foreach (var question in questions)
            {
                text.Append("- ").AppendLine(question.Question);
            }
        }

        return text.ToString().Trim();
    }

    public static string RenderLines(IEnumerable<string> lines) =>
        string.Join("\n\n", lines.Where(line => !string.IsNullOrWhiteSpace(line)));

    private static void Append(StringBuilder text, string heading, string? value)
    {
        text.Append(heading).AppendLine(":");
        text.AppendLine(string.IsNullOrWhiteSpace(value) ? "(empty)" : value.Trim());
        text.AppendLine();
    }
}
