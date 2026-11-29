using System.Text;
using ProductByAgents.Api.DTOs;
using ProductByAgents.Api.Models;

namespace ProductByAgents.Api.Services;

public static class SpecificationMarkdown
{
    private static readonly Dictionary<string, string> Headings = new(StringComparer.OrdinalIgnoreCase)
    {
        ["overview"] = DocumentSections.Overview,
        ["problem statement"] = DocumentSections.ProblemStatement,
        ["problemstatement"] = DocumentSections.ProblemStatement,
        ["target users"] = DocumentSections.TargetUsers,
        ["targetusers"] = DocumentSections.TargetUsers,
        ["initial scope"] = DocumentSections.InitialScope,
        ["initialscope"] = DocumentSections.InitialScope,
        ["user flow"] = DocumentSections.UserFlow,
        ["userflow"] = DocumentSections.UserFlow,
        ["architecture"] = DocumentSections.Architecture,
        ["edge cases"] = DocumentSections.EdgeCases,
        ["edgecases"] = DocumentSections.EdgeCases,
        ["non-functional"] = DocumentSections.NonFunctional,
        ["non functional"] = DocumentSections.NonFunctional,
        ["nonfunctional"] = DocumentSections.NonFunctional
    };

    public static DocumentRequest ToRequest(string markdown, string changedBy)
    {
        var sections = new Dictionary<string, StringBuilder>(StringComparer.Ordinal);
        string? current = null;
        var preamble = new StringBuilder();

        foreach (var line in markdown.Replace("\r\n", "\n").Split('\n'))
        {
            if (TryReadHeading(line, out var section))
            {
                current = section;
                if (!sections.ContainsKey(section))
                {
                    sections[section] = new StringBuilder();
                }

                continue;
            }

            if (current is null)
            {
                preamble.AppendLine(line);
            }
            else
            {
                sections[current].AppendLine(line);
            }
        }

        var overview = Read(sections, DocumentSections.Overview);
        var preambleText = preamble.ToString().Trim();
        if (preambleText.Length > 0)
        {
            overview = overview is null ? preambleText : $"{preambleText}\n\n{overview}";
        }

        return new DocumentRequest
        {
            Overview = overview,
            ProblemStatement = Read(sections, DocumentSections.ProblemStatement),
            TargetUsers = Read(sections, DocumentSections.TargetUsers),
            InitialScope = Read(sections, DocumentSections.InitialScope),
            UserFlow = Read(sections, DocumentSections.UserFlow),
            Architecture = Read(sections, DocumentSections.Architecture),
            EdgeCases = Read(sections, DocumentSections.EdgeCases),
            NonFunctional = Read(sections, DocumentSections.NonFunctional),
            ChangedBy = changedBy
        };
    }

    private static bool TryReadHeading(string line, out string section)
    {
        section = string.Empty;
        if (!line.StartsWith("## ", StringComparison.Ordinal))
        {
            return false;
        }

        var heading = line[3..].Trim().TrimEnd('#').Trim();
        return Headings.TryGetValue(heading, out section!);
    }

    private static string? Read(Dictionary<string, StringBuilder> sections, string name)
    {
        if (!sections.TryGetValue(name, out var builder))
        {
            return null;
        }

        var text = builder.ToString().Trim();
        return text.Length == 0 ? null : text;
    }
}
