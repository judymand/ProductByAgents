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
        var reviewed = await DraftWithReviewAsync(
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
            cancellationToken,
            checkRevisionKeepsDraft: true);
        var generated = reviewed.Items;
        var storyLimit = reviewed.Revised
            ? ArtifactCandidateFilter.MaxUserStoriesAfterRevision
            : ArtifactCandidateFilter.MaxUserStories;
        var requests = ArtifactCandidateFilter
            .TakeNew(
                generated,
                existing.Select(story => story.Title),
                storyLimit,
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
        var storyList = string.Join(
            "\n",
            existingStories
                .Select(story => story.Title?.Trim())
                .Where(title => !string.IsNullOrWhiteSpace(title))
                .Select(title => $"- {title}"));
        var generated = (await DraftWithReviewAsync(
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
                $"{task.Title}\nStory: {(string.IsNullOrWhiteSpace(task.UserStoryTitle) ? "Foundation" : task.UserStoryTitle)}\nEstimate: {task.Estimate}\n{task.Description}")),
            log,
            cancellationToken,
            items => ArtifactCandidateFilter.TaskCoverageGap(existingStories, existing, items),
            "Review these tasks. Every user story in this list needs at least one task. A foundation task covers no story.\n"
                + storyList)).Items;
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
        var generated = (await DraftWithReviewAsync(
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
                $"{risk.Title} ({risk.Severity})\nDescription: {risk.Description}\nImpact: {risk.Impact}\nMitigation: {risk.Mitigation}")),
            log,
            cancellationToken)).Items;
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
                Impact = risk.Impact,
                Severity = risk.Severity,
                Mitigation = risk.Mitigation,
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
        var generated = (await DraftWithReviewAsync(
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
            cancellationToken)).Items;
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

    public async Task<IReadOnlyList<string>?> SyncSpecificationAsync(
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
        var existingTasks = await tasks.ListAsync(projectId, cancellationToken) ?? [];
        var hasDecisions = existingDecisions.Any(decision =>
            string.Equals(decision.Status, DecisionStatus.Accepted, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(decision.Title));
        var hasTasks = existingTasks.Any(task => !string.IsNullOrWhiteSpace(task.Title));
        if (document is null || (!hasDecisions && !hasTasks))
        {
            log?.Report(
                ProjectGenerationSteps.SpecificationSync,
                GenerationPhases.Saved,
                "Specification Agent",
                "The specification has no later choices to align with.");
            return [];
        }

        log?.Report(
            ProjectGenerationSteps.SpecificationSync,
            GenerationPhases.Drafting,
            "Specification Agent",
            "Specification Agent is aligning the specification with the accepted decisions and the data model.");
        await SayAsync(
            projectId,
            "Specification Agent",
            "Product Manager",
            "I am aligning the scope and the data model with the accepted decisions and the tasks.",
            cancellationToken);
        var aligned = await agents.SyncSpecificationAsync(
            ProjectAgentContext.Message(project),
            ProjectAgentContext.ForSpecificationSync(document, existingDecisions, existingTasks),
            cancellationToken);
        await usageCosts.RecordAsync(
            projectId,
            UsageCostTypes.InitialGeneration,
            "Aligned specification",
            aligned.Usage.InputTokens,
            aligned.Usage.OutputTokens,
            cancellationToken);

        var updates = new (string Section, string? Current, string? Next, string Label)[]
        {
            (DocumentSections.InitialScope, document.InitialScope, aligned.InitialScope, "Initial scope"),
            (DocumentSections.UserFlow, document.UserFlow, aligned.UserFlow, "User flow"),
            (DocumentSections.Architecture, document.Architecture, aligned.Architecture, "Architecture"),
            (DocumentSections.EdgeCases, document.EdgeCases, aligned.EdgeCases, "Edge cases"),
        };
        var changed = new List<string>();
        foreach (var update in updates)
        {
            if (string.IsNullOrWhiteSpace(update.Next)
                || string.Equals(update.Current?.Trim(), update.Next.Trim(), StringComparison.Ordinal))
            {
                continue;
            }

            var saved = await documents.UpdateSectionAsync(
                projectId,
                update.Section,
                update.Next.Trim(),
                "Specification Agent",
                cancellationToken);
            if (saved is not null)
            {
                changed.Add(update.Label);
            }
        }

        var note = changed.Count == 0
            ? "The specification already matches the accepted decisions and the data model."
            : $"Updated {string.Join(", ", changed)} so the specification matches the accepted decisions and the data model.";
        log?.Report(
            ProjectGenerationSteps.SpecificationSync,
            GenerationPhases.Saved,
            "Specification Agent",
            note);
        if (changed.Count > 0)
        {
            log?.Report(
                ProjectGenerationSteps.Specification,
                GenerationPhases.Saved,
                "Specification Agent",
                note);
        }

        await SayAsync(projectId, "Specification Agent", "Product Manager", note, cancellationToken);
        return changed;
    }

    private readonly record struct ReviewedDraft<T>(IReadOnlyList<T> Items, bool Revised);

    private async Task<ReviewedDraft<T>> DraftWithReviewAsync<T>(
        int projectId,
        string step,
        string actor,
        string noun,
        string reviewType,
        string? context,
        Func<string?, string?, CancellationToken, Task<AgentGenerationResult<T>>> generate,
        Func<IReadOnlyList<T>, string> render,
        IGenerationLog? log,
        CancellationToken cancellationToken,
        Func<IReadOnlyList<T>, string?>? coverageGap = null,
        string? reviewRequest = null,
        bool checkRevisionKeepsDraft = false)
    {
        log?.Report(step, GenerationPhases.Drafting, actor, $"{actor} is writing {noun}.");
        AgentGenerationResult<T> draft;
        try
        {
            draft = await generate(context, null, cancellationToken);
        }
        catch (AgentsUnavailableException exception)
        {
            var failed = $"I could not write the {noun}. {exception.Message}";
            log?.Report(step, GenerationPhases.Drafting, actor, failed);
            await SayAsync(projectId, actor, RoleFor(actor), failed, cancellationToken);
            throw;
        }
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
            var request = string.IsNullOrWhiteSpace(reviewRequest) ? $"Review these {noun}." : reviewRequest;
            review = await agents.ReviewAsync(reviewType, request, render(draft.Items), cancellationToken);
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
            await RejectUncoveredAsync(projectId, step, coverageGap, draft.Items, log, cancellationToken);
            return new ReviewedDraft<T>(draft.Items, false);
        }

        var comments = CoverageComments(review.Response.Message, coverageGap?.Invoke(draft.Items));
        if (ReviewOutcome.IsApproved(comments))
        {
            log?.Report(step, GenerationPhases.Reviewing, "Reviewer Agent", $"Reviewer Agent approved {noun}.");
            await SayAsync(projectId, "Reviewer Agent", "Reviewer", "Approved.", cancellationToken);
            return new ReviewedDraft<T>(draft.Items, false);
        }

        if (string.IsNullOrWhiteSpace(comments))
        {
            var missingReview = $"The reviewer returned no comments on the {noun}. The draft will be saved.";
            log?.Report(step, GenerationPhases.Reviewing, "Reviewer Agent", missingReview);
            await SayAsync(projectId, "Reviewer Agent", "Reviewer", missingReview, cancellationToken);
            return new ReviewedDraft<T>(draft.Items, false);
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
                await RejectUncoveredAsync(projectId, step, coverageGap, draft.Items, log, cancellationToken);
                return new ReviewedDraft<T>(draft.Items, false);
            }

            var revisedText = render(revised.Items);
            await SayAsync(projectId, actor, RoleFor(actor), revisedText, cancellationToken);
            if (checkRevisionKeepsDraft)
            {
                var kept = await RevisionKeepsDraftAsync(
                    projectId,
                    step,
                    noun,
                    reviewType,
                    render(draft.Items),
                    revisedText,
                    log,
                    cancellationToken);
                if (!kept)
                {
                    await RejectUncoveredAsync(projectId, step, coverageGap, draft.Items, log, cancellationToken);
                    return new ReviewedDraft<T>(draft.Items, false);
                }
            }

            await RejectUncoveredAsync(projectId, step, coverageGap, revised.Items, log, cancellationToken);
            return new ReviewedDraft<T>(revised.Items, true);
        }
        catch (AgentsUnavailableException)
        {
            var failed = $"I could not revise the {noun}, so the first draft will be saved.";
            log?.Report(step, GenerationPhases.Revising, actor, failed);
            await SayAsync(projectId, actor, RoleFor(actor), failed, cancellationToken);
            await RejectUncoveredAsync(projectId, step, coverageGap, draft.Items, log, cancellationToken);
            return new ReviewedDraft<T>(draft.Items, false);
        }
    }

    private async Task<bool> RevisionKeepsDraftAsync(
        int projectId,
        string step,
        string noun,
        string reviewType,
        string firstDraft,
        string revision,
        IGenerationLog? log,
        CancellationToken cancellationToken)
    {
        log?.Report(
            step,
            GenerationPhases.Reviewing,
            "Reviewer Agent",
            $"Reviewer Agent is checking that the revised {noun} still include the first draft.");
        AgentReply review;
        try
        {
            var request =
                "Check only whether every requirement from the first draft is still present in the revised "
                + noun
                + ". A requirement may be split across stories or merged into another story when the requirement itself remains. "
                + "Do not comment on other quality issues. "
                + "If a requirement was omitted to stay within a length limit, name it. "
                + "If every requirement remains, reply with exactly: Approved\n\nFirst draft:\n"
                + firstDraft;
            review = await agents.ReviewAsync(reviewType, request, revision, cancellationToken);
            await usageCosts.RecordAsync(
                projectId,
                UsageCostTypes.InitialGeneration,
                $"Checked {noun} against the first draft",
                review.Usage.InputTokens,
                review.Usage.OutputTokens,
                cancellationToken);
        }
        catch (AgentsUnavailableException)
        {
            var missed = $"I could not check that the revised {noun} kept the first draft. The revision will be saved.";
            log?.Report(step, GenerationPhases.Reviewing, "Reviewer Agent", missed);
            await SayAsync(projectId, "Reviewer Agent", "Reviewer", missed, cancellationToken);
            return true;
        }

        var comments = review.Response.Message;
        if (ReviewOutcome.IsApproved(comments))
        {
            log?.Report(
                step,
                GenerationPhases.Reviewing,
                "Reviewer Agent",
                $"Reviewer Agent confirmed the revised {noun} keep the first draft.");
            await SayAsync(projectId, "Reviewer Agent", "Reviewer", "Approved.", cancellationToken);
            return true;
        }

        if (string.IsNullOrWhiteSpace(comments))
        {
            var missing = $"The reviewer returned no comments on whether the revised {noun} kept the first draft. The revision will be saved.";
            log?.Report(step, GenerationPhases.Reviewing, "Reviewer Agent", missing);
            await SayAsync(projectId, "Reviewer Agent", "Reviewer", missing, cancellationToken);
            return true;
        }

        var dropped = $"The revised {noun} omit requirements from the first draft, so the first draft will be saved.\n\n{comments.Trim()}";
        log?.Report(step, GenerationPhases.Reviewing, "Reviewer Agent", dropped);
        log?.AddError(dropped);
        await SayAsync(projectId, "Reviewer Agent", "Reviewer", dropped, cancellationToken);
        return false;
    }

    private static string? CoverageComments(string? comments, string? gap)
    {
        if (string.IsNullOrWhiteSpace(gap))
        {
            return comments;
        }

        if (string.IsNullOrWhiteSpace(comments) || ReviewOutcome.IsApproved(comments))
        {
            return gap;
        }

        return $"{comments.Trim()}\n\n{gap}";
    }

    private async Task RejectUncoveredAsync<T>(
        int projectId,
        string step,
        Func<IReadOnlyList<T>, string?>? coverageGap,
        IReadOnlyList<T> items,
        IGenerationLog? log,
        CancellationToken cancellationToken)
    {
        var gap = coverageGap?.Invoke(items);
        if (string.IsNullOrWhiteSpace(gap))
        {
            return;
        }

        log?.Report(step, GenerationPhases.Reviewing, "Reviewer Agent", gap);
        log?.AddError(gap);
        await SayAsync(projectId, "Reviewer Agent", "Reviewer", gap, cancellationToken);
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
