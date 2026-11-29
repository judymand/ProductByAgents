using ProductByAgents.Api.DTOs;
using ProductByAgents.Api.Models;

namespace ProductByAgents.Api.Services;

public class ArtifactGenerationService(
    IUserStoryService stories,
    IProjectTaskService tasks,
    IRiskService risks,
    IDecisionService decisions,
    IOpenQuestionService questions,
    IProjectService projects,
    IDocumentService documents,
    IAgentClient agents,
    IUsageCostService usageCosts,
    IAgentConversationService conversations) : IArtifactGenerationService
{
    public async Task<IReadOnlyList<UserStoryResponse>?> GenerateUserStoriesAsync(
        int projectId,
        CancellationToken cancellationToken,
        IGenerationLog? log = null)
    {
        var project = await projects.GetByIdAsync(projectId, cancellationToken);
        if (project is null)
        {
            return null;
        }

        var document = await documents.GetByProjectIdAsync(projectId, cancellationToken);
        var existingDecisions = await decisions.ListAsync(projectId, cancellationToken) ?? [];
        var existing = await stories.ListAsync(projectId, cancellationToken) ?? [];
        var context = ProjectAgentContext.ForUserStories(document, existingDecisions, existing);
        var generated = await DraftWithReviewAsync(
            projectId,
            ProjectGenerationSteps.UserStories,
            "Product Agent",
            "user stories",
            "user_stories",
            context,
            (draftContext, review, token) => agents.GenerateUserStoriesAsync(
                ProjectAgentContext.Message(project),
                draftContext,
                review,
                token),
            items => ReviewOutcome.RenderLines(items.Select(story =>
                $"{story.Title}\n{story.Description}\nAcceptance criteria: {story.AcceptanceCriteria}")),
            log,
            cancellationToken);
        var requests = ArtifactCandidateFilter
            .TakeNew(
                generated,
                existing.Select(story => story.Title),
                ArtifactCandidateFilter.MaxUserStories,
                story => story.Title)
            .Select(story => new UserStoryRequest
            {
                Title = story.Title,
                Description = story.Description,
                AcceptanceCriteria = story.AcceptanceCriteria,
                Status = UserStoryStatus.Draft
            })
            .ToList();
        var created = await stories.CreateManyAsync(projectId, requests, cancellationToken);
        log?.Report(
            ProjectGenerationSteps.UserStories,
            GenerationPhases.Saved,
            "Product Agent",
            requests.Count == 0 ? "No new user stories to save." : $"Saved {requests.Count} user stories.");
        return created;
    }

    public async Task<IReadOnlyList<TaskResponse>?> GenerateTasksAsync(
        int projectId,
        CancellationToken cancellationToken,
        IGenerationLog? log = null)
    {
        var project = await projects.GetByIdAsync(projectId, cancellationToken);
        if (project is null)
        {
            return null;
        }

        var document = await documents.GetByProjectIdAsync(projectId, cancellationToken);
        var existingDecisions = await decisions.ListAsync(projectId, cancellationToken) ?? [];
        var existingStories = await stories.ListAsync(projectId, cancellationToken) ?? [];
        var existing = await tasks.ListAsync(projectId, cancellationToken) ?? [];
        var context = ProjectAgentContext.ForTasks(document, existingDecisions, existingStories, existing);
        var generated = await DraftWithReviewAsync(
            projectId,
            ProjectGenerationSteps.Tasks,
            "Engineer Agent",
            "tasks",
            "tasks",
            context,
            (draftContext, review, token) => agents.GenerateTasksAsync(
                ProjectAgentContext.Message(project),
                draftContext,
                review,
                token),
            items => ReviewOutcome.RenderLines(items.Select(task =>
                $"{task.Title}\nStory: {task.UserStoryTitle}\nEstimate: {task.Estimate}\n{task.Description}")),
            log,
            cancellationToken);
        var requests = ArtifactCandidateFilter
            .TakeTasks(generated, existing, existingStories)
            .Select(linked => new TaskRequest
            {
                Title = linked.Task.Title,
                Description = linked.Task.Description,
                Estimate = linked.Task.Estimate,
                Status = ProjectTaskStatus.Todo,
                UserStoryId = linked.UserStoryId
            })
            .ToList();
        var created = await tasks.CreateManyAsync(projectId, requests, cancellationToken);
        log?.Report(
            ProjectGenerationSteps.Tasks,
            GenerationPhases.Saved,
            "Engineer Agent",
            requests.Count == 0 ? "No new tasks to save." : $"Saved {requests.Count} tasks.");
        return created;
    }

    public async Task<IReadOnlyList<RiskResponse>?> GenerateRisksAsync(
        int projectId,
        CancellationToken cancellationToken,
        IGenerationLog? log = null)
    {
        var project = await projects.GetByIdAsync(projectId, cancellationToken);
        if (project is null)
        {
            return null;
        }

        var document = await documents.GetByProjectIdAsync(projectId, cancellationToken);
        var existingDecisions = await decisions.ListAsync(projectId, cancellationToken) ?? [];
        var existing = await risks.ListAsync(projectId, cancellationToken) ?? [];
        var context = ProjectAgentContext.ForRisks(document, existingDecisions, existing);
        var generated = await DraftWithReviewAsync(
            projectId,
            ProjectGenerationSteps.Risks,
            "Risk Agent",
            "risks",
            "risks",
            context,
            (draftContext, review, token) => agents.GenerateRisksAsync(
                ProjectAgentContext.Message(project),
                draftContext,
                review,
                token),
            items => ReviewOutcome.RenderLines(items.Select(risk =>
                $"{risk.Title} ({risk.Severity})\n{risk.Description}")),
            log,
            cancellationToken);
        var requests = ArtifactCandidateFilter
            .TakeNew(
                generated,
                existing.Select(risk => risk.Title),
                ArtifactCandidateFilter.MaxRisks,
                risk => risk.Title)
            .Select(risk => new RiskRequest
            {
                Title = risk.Title,
                Description = risk.Description,
                Severity = risk.Severity,
                Status = RiskStatus.Open
            })
            .ToList();
        var created = await risks.CreateManyAsync(projectId, requests, cancellationToken);
        log?.Report(
            ProjectGenerationSteps.Risks,
            GenerationPhases.Saved,
            "Risk Agent",
            requests.Count == 0 ? "No new risks to save." : $"Saved {requests.Count} risks.");
        return created;
    }

    public async Task<IReadOnlyList<DecisionResponse>?> GenerateDecisionsAsync(
        int projectId,
        CancellationToken cancellationToken,
        IGenerationLog? log = null)
    {
        var project = await projects.GetByIdAsync(projectId, cancellationToken);
        if (project is null)
        {
            return null;
        }

        var document = await documents.GetByProjectIdAsync(projectId, cancellationToken);
        var existing = await decisions.ListAsync(projectId, cancellationToken) ?? [];
        var openQuestions = await questions.ListAsync(projectId, cancellationToken) ?? [];
        var context = ProjectAgentContext.ForDecisions(document, existing, openQuestions);
        var generated = await DraftWithReviewAsync(
            projectId,
            ProjectGenerationSteps.Decisions,
            "Decision Agent",
            "decisions",
            "decisions",
            context,
            (draftContext, review, token) => agents.GenerateDecisionsAsync(
                ProjectAgentContext.Message(project),
                draftContext,
                review,
                token),
            items => ReviewOutcome.RenderLines(items.Select(decision =>
                $"{decision.Title} ({decision.Status})\n{decision.Description}")),
            log,
            cancellationToken);
        var requests = ArtifactCandidateFilter
            .TakeNew(
                generated,
                existing.Select(decision => decision.Title),
                ArtifactCandidateFilter.MaxDecisions,
                decision => decision.Title)
            .Select(decision => new DecisionRequest
            {
                Title = decision.Title,
                Description = decision.Description,
                Status = decision.Status
            })
            .ToList();
        var created = await decisions.CreateManyAsync(projectId, requests, cancellationToken);
        log?.Report(
            ProjectGenerationSteps.Decisions,
            GenerationPhases.Saved,
            "Decision Agent",
            requests.Count == 0 ? "No new decisions to save." : $"Saved {requests.Count} decisions.");
        return created;
    }

    public async Task<IReadOnlyList<OpenQuestionResponse>?> ResolveAnsweredQuestionsAsync(
        int projectId,
        CancellationToken cancellationToken,
        IGenerationLog? log = null)
    {
        var project = await projects.GetByIdAsync(projectId, cancellationToken);
        if (project is null)
        {
            return null;
        }

        var open = (await questions.ListAsync(projectId, cancellationToken) ?? [])
            .Where(question => !string.Equals(question.Status, OpenQuestionStatus.Resolved, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (open.Count == 0)
        {
            log?.Report(
                ProjectGenerationSteps.OpenQuestions,
                GenerationPhases.Saved,
                "Specification Agent",
                "No open questions to close.");
            return open;
        }

        log?.Report(
            ProjectGenerationSteps.OpenQuestions,
            GenerationPhases.Drafting,
            "Specification Agent",
            "Specification Agent is closing questions the specification already answers.");
        await conversations.AppendAsync(
            projectId,
            AgentConversationTopics.BuildKey,
            AgentConversationTopics.BuildTopic,
            "Specification Agent",
            "Product Manager",
            "I am checking which open questions the specification already answers.",
            cancellationToken);
        var document = await documents.GetByProjectIdAsync(projectId, cancellationToken);
        var existingDecisions = await decisions.ListAsync(projectId, cancellationToken) ?? [];
        var generated = await agents.ResolveOpenQuestionsAsync(
            ProjectAgentContext.Message(project),
            ProjectAgentContext.ForQuestionReconcile(document, existingDecisions, open),
            cancellationToken);
        await usageCosts.RecordAsync(
            projectId,
            UsageCostTypes.InitialGeneration,
            "Closed answered questions",
            generated.Usage.InputTokens,
            generated.Usage.OutputTokens,
            cancellationToken);
        var closed = 0;
        foreach (var question in generated.Items)
        {
            var matches = open
                .Where(item => OpenQuestionText.Same(item.Question, question))
                .ToList();
            if (matches.Count != 1)
            {
                continue;
            }

            await questions.SetStatusAsync(
                projectId,
                matches[0].Question,
                OpenQuestionStatus.Resolved,
                cancellationToken);
            closed++;
        }

        var closedNote = closed == 0
            ? "No open questions were already answered."
            : $"Closed {closed} answered questions.";
        log?.Report(
            ProjectGenerationSteps.OpenQuestions,
            GenerationPhases.Saved,
            "Specification Agent",
            closedNote);
        await conversations.AppendAsync(
            projectId,
            AgentConversationTopics.BuildKey,
            AgentConversationTopics.BuildTopic,
            "Specification Agent",
            "Product Manager",
            closedNote,
            cancellationToken);
        return await questions.ListAsync(projectId, cancellationToken);
    }

    private async Task<IReadOnlyList<T>> DraftWithReviewAsync<T>(
        int projectId,
        string step,
        string actor,
        string noun,
        string reviewType,
        string? context,
        Func<string?, string?, CancellationToken, Task<AgentGenerationResult<T>>> generate,
        Func<IReadOnlyList<T>, string> render,
        IGenerationLog? log,
        CancellationToken cancellationToken)
    {
        log?.Report(step, GenerationPhases.Drafting, actor, $"{actor} is writing {noun}.");
        var draft = await generate(context, null, cancellationToken);
        await SayAsync(projectId, actor, RoleFor(actor), render(draft.Items), cancellationToken);
        await usageCosts.RecordAsync(
            projectId,
            UsageCostTypes.InitialGeneration,
            $"Drafted {noun}",
            draft.Usage.InputTokens,
            draft.Usage.OutputTokens,
            cancellationToken);

        AgentReply review;
        try
        {
            log?.Report(step, GenerationPhases.Reviewing, "Reviewer Agent", $"Reviewer Agent is checking {noun}.");
            review = await agents.ReviewAsync(reviewType, $"Review these {noun}.", render(draft.Items), cancellationToken);
            await usageCosts.RecordAsync(
                projectId,
                UsageCostTypes.InitialGeneration,
                $"Reviewed {noun}",
                review.Usage.InputTokens,
                review.Usage.OutputTokens,
                cancellationToken);
        }
        catch (AgentsUnavailableException)
        {
            var missed = $"I could not check the {noun}. The first draft will be saved.";
            log?.Report(step, GenerationPhases.Reviewing, "Reviewer Agent", missed);
            await SayAsync(projectId, "Reviewer Agent", "Reviewer", missed, cancellationToken);
            return draft.Items;
        }

        var comments = review.Response.Message;
        if (string.IsNullOrWhiteSpace(comments) || ReviewOutcome.IsApproved(comments))
        {
            log?.Report(step, GenerationPhases.Reviewing, "Reviewer Agent", $"Reviewer Agent approved {noun}.");
            await SayAsync(projectId, "Reviewer Agent", "Reviewer", "Approved.", cancellationToken);
            return draft.Items;
        }

        log?.Report(step, GenerationPhases.Reviewing, "Reviewer Agent", comments);
        await SayAsync(projectId, "Reviewer Agent", "Reviewer", comments, cancellationToken);
        log?.Report(step, GenerationPhases.Revising, actor, $"{actor} is revising {noun}.");
        try
        {
            var revised = await generate(ReviewOutcome.WithDraft(context, render(draft.Items)), comments, cancellationToken);
            await usageCosts.RecordAsync(
                projectId,
                UsageCostTypes.InitialGeneration,
                $"Revised {noun}",
                revised.Usage.InputTokens,
                revised.Usage.OutputTokens,
                cancellationToken);
            if (revised.Items.Count == 0 && draft.Items.Count > 0)
            {
                var empty = $"I could not produce a revision, so the first draft will be saved.";
                log?.Report(step, GenerationPhases.Revising, actor, empty);
                await SayAsync(projectId, actor, RoleFor(actor), empty, cancellationToken);
                return draft.Items;
            }

            await SayAsync(projectId, actor, RoleFor(actor), render(revised.Items), cancellationToken);
            return revised.Items;
        }
        catch (AgentsUnavailableException)
        {
            var failed = $"I could not revise the {noun}, so the first draft will be saved.";
            log?.Report(step, GenerationPhases.Revising, actor, failed);
            await SayAsync(projectId, actor, RoleFor(actor), failed, cancellationToken);
            return draft.Items;
        }
    }

    private Task SayAsync(
        int projectId,
        string author,
        string role,
        string body,
        CancellationToken cancellationToken) =>
        conversations.AppendAsync(
            projectId,
            AgentConversationTopics.BuildKey,
            AgentConversationTopics.BuildTopic,
            author,
            role,
            string.IsNullOrWhiteSpace(body) ? "(empty)" : body,
            cancellationToken);

    private static string RoleFor(string actor) => actor switch
    {
        "Engineer Agent" => "Software Engineer",
        "Risk Agent" => "Risk Analyst",
        "Decision Agent" => "Decision Analyst",
        "Reviewer Agent" => "Reviewer",
        _ => "Product Manager"
    };
}
