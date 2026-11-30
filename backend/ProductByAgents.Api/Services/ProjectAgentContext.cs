using System.Text;
using ProductByAgents.Api.DTOs;
using ProductByAgents.Api.Models;

namespace ProductByAgents.Api.Services;

public static class ProjectAgentContext
{
    public static string Message(ProjectResponse project)
    {
        var name = project.Name.Trim();
        var description = project.Description.Trim();
        return description.Length == 0 ? name : $"{name}\n\n{description}";
    }

    public static string? Specification(DocumentResponse? document)
    {
        var text = new StringBuilder();
        AppendSpecification(text, document);
        return Finish(text);
    }

    public static string? ForDecisions(
        DocumentResponse? document,
        IReadOnlyList<DecisionResponse>? decisions,
        IReadOnlyList<OpenQuestionResponse>? questions)
    {
        var text = new StringBuilder();
        AppendSpecification(text, document);
        AppendAcceptedDecisions(text, decisions);
        AppendOpenQuestions(text, questions);
        AppendRecordedTitles(text, "decisions", decisions?.Select(decision => decision.Title));
        return Finish(text);
    }

    public static string? ForQuestionReconcile(
        DocumentResponse? document,
        IReadOnlyList<DecisionResponse>? decisions,
        IReadOnlyList<OpenQuestionResponse> questions)
    {
        var text = new StringBuilder();
        AppendSpecification(text, document);
        AppendAcceptedDecisions(text, decisions);
        AppendOpenQuestions(text, questions);
        return Finish(text);
    }

    public static string? ForUserStories(
        DocumentResponse? document,
        IReadOnlyList<DecisionResponse>? decisions,
        IReadOnlyList<UserStoryResponse>? stories)
    {
        var text = new StringBuilder();
        AppendSpecification(text, document);
        AppendAcceptedDecisions(text, decisions);
        AppendRecordedTitles(text, "user stories", stories?.Select(story => story.Title));
        return Finish(text);
    }

    public static string? ForTasks(
        DocumentResponse? document,
        IReadOnlyList<DecisionResponse>? decisions,
        IReadOnlyList<UserStoryResponse>? stories,
        IReadOnlyList<TaskResponse>? tasks)
    {
        var text = new StringBuilder();
        AppendSpecification(text, document);
        AppendAcceptedDecisions(text, decisions);
        AppendUserStories(text, stories);
        AppendRecordedTitles(text, "tasks", tasks?.Select(task => task.Title));
        return Finish(text);
    }

    public static string? ForSpecificationSync(
        DocumentResponse? document,
        IReadOnlyList<DecisionResponse>? decisions,
        IReadOnlyList<TaskResponse>? tasks)
    {
        var text = new StringBuilder();
        AppendSpecification(text, document);
        AppendAcceptedDecisions(text, decisions);
        AppendTasks(text, tasks);
        return Finish(text);
    }

    public static string? ForRisks(
        DocumentResponse? document,
        IReadOnlyList<DecisionResponse>? decisions,
        IReadOnlyList<RiskResponse>? risks)
    {
        var text = new StringBuilder();
        AppendSpecification(text, document);
        AppendAcceptedDecisions(text, decisions);
        AppendRecordedTitles(text, "risks", risks?.Select(risk => risk.Title));
        return Finish(text);
    }

    private static void AppendSpecification(StringBuilder text, DocumentResponse? document)
    {
        if (document is null)
        {
            return;
        }

        AppendSection(text, "Overview", document.Overview);
        AppendSection(text, "Problem Statement", document.ProblemStatement);
        AppendSection(text, "Target Users", document.TargetUsers);
        AppendSection(text, "Initial Scope", document.InitialScope);
        AppendSection(text, "User Flow", document.UserFlow);
        AppendSection(text, "Architecture", document.Architecture);
        AppendSection(text, "Edge Cases", document.EdgeCases);
        AppendSection(text, "Non-Functional", document.NonFunctional);
    }

    private static void AppendAcceptedDecisions(StringBuilder text, IReadOnlyList<DecisionResponse>? decisions)
    {
        if (decisions is null || decisions.Count == 0)
        {
            return;
        }

        var accepted = decisions
            .Where(decision =>
                string.Equals(decision.Status, DecisionStatus.Accepted, StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(decision.Title))
            .ToList();
        if (accepted.Count == 0)
        {
            return;
        }

        AppendBreak(text);
        text.Append("## Accepted decisions");
        foreach (var decision in accepted)
        {
            text.AppendLine();
            text.AppendLine();
            text.Append("### ");
            text.AppendLine(decision.Title.Trim());
            if (!string.IsNullOrWhiteSpace(decision.Description))
            {
                text.AppendLine(decision.Description.Trim());
            }
        }
    }

    private static void AppendUserStories(StringBuilder text, IReadOnlyList<UserStoryResponse>? stories)
    {
        if (stories is null || stories.Count == 0)
        {
            return;
        }

        AppendBreak(text);
        text.Append("## User Stories");
        foreach (var story in stories)
        {
            if (string.IsNullOrWhiteSpace(story.Title))
            {
                continue;
            }

            text.AppendLine();
            text.AppendLine();
            text.Append("### ");
            text.AppendLine(story.Title.Trim());
            text.Append("userStoryTitle: ");
            text.AppendLine(story.Title.Trim());
            if (!string.IsNullOrWhiteSpace(story.Description))
            {
                text.AppendLine(story.Description.Trim());
            }

            if (!string.IsNullOrWhiteSpace(story.AcceptanceCriteria))
            {
                text.Append("Acceptance criteria: ");
                text.Append(story.AcceptanceCriteria.Trim());
            }
        }
    }

    private static void AppendTasks(StringBuilder text, IReadOnlyList<TaskResponse>? tasks)
    {
        if (tasks is null || tasks.Count == 0)
        {
            return;
        }

        AppendBreak(text);
        text.Append("## Tasks");
        foreach (var task in tasks)
        {
            if (string.IsNullOrWhiteSpace(task.Title))
            {
                continue;
            }

            text.AppendLine();
            text.AppendLine();
            text.Append("### ");
            text.AppendLine(task.Title.Trim());
            if (task.UserStoryId is null)
            {
                text.AppendLine("Foundation task.");
            }

            if (!string.IsNullOrWhiteSpace(task.Description))
            {
                text.AppendLine(task.Description.Trim());
            }
        }
    }

    private static void AppendOpenQuestions(StringBuilder text, IReadOnlyList<OpenQuestionResponse>? questions)
    {
        if (questions is null || questions.Count == 0)
        {
            return;
        }

        var open = questions
            .Where(question =>
                !string.Equals(question.Status, OpenQuestionStatus.Resolved, StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(question.Question))
            .Select(question => question.Question.Trim())
            .ToList();
        if (open.Count == 0)
        {
            return;
        }

        AppendBreak(text);
        text.AppendLine("## Open questions");
        foreach (var question in open)
        {
            text.Append("- ");
            text.AppendLine(question);
        }
    }

    private static void AppendRecordedTitles(StringBuilder text, string label, IEnumerable<string>? titles)
    {
        var recorded = (titles ?? [])
            .Where(title => !string.IsNullOrWhiteSpace(title))
            .Select(title => title.Trim())
            .ToList();
        if (recorded.Count == 0)
        {
            return;
        }

        AppendBreak(text);
        text.Append("## Already recorded ");
        text.AppendLine(label);
        text.AppendLine("Do not repeat these. Return only items that are not already listed.");
        foreach (var title in recorded)
        {
            text.Append("- ");
            text.AppendLine(title);
        }
    }

    private static void AppendSection(StringBuilder text, string heading, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        AppendBreak(text);
        text.Append("## ");
        text.AppendLine(heading);
        text.Append(value.Trim());
    }

    private static void AppendBreak(StringBuilder text)
    {
        if (text.Length == 0)
        {
            return;
        }

        text.AppendLine();
        text.AppendLine();
    }

    private static string? Finish(StringBuilder text)
    {
        var result = text.ToString().Trim();
        return result.Length == 0 ? null : result;
    }
}
