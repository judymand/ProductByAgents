using ProductByAgents.Api.DTOs;
using ProductByAgents.Api.Models;

namespace ProductByAgents.Api.Services;

public class DocumentRefinementService(
    IProjectService projects,
    IDocumentService documents,
    IOpenQuestionService openQuestions,
    IAgentClient agents,
    IDiscussionSessionStore sessions,
    IUsageCostService usageCosts,
    IAgentConversationService conversations) : IDocumentRefinementService
{
    public async Task<GenerateDocumentResult> GenerateInitialAsync(
        int projectId,
        CancellationToken cancellationToken,
        IGenerationLog? log = null)
    {
        var project = await projects.GetByIdAsync(projectId, cancellationToken);
        if (project is null)
        {
            return new GenerateDocumentResult(DocumentRefinementStatus.ProjectNotFound, null);
        }

        var existing = await documents.GetByProjectIdAsync(projectId, cancellationToken);
        if (existing is not null)
        {
            return new GenerateDocumentResult(DocumentRefinementStatus.DocumentAlreadyExists, existing);
        }

        log?.Report(
            ProjectGenerationSteps.Specification,
            GenerationPhases.Drafting,
            "Specification Agent",
            "Specification Agent is writing the specification.");
        await conversations.AppendOpeningAsync(
            projectId,
            AgentConversationTopics.BuildKey,
            AgentConversationTopics.BuildTopic,
            "You",
            "Owner",
            $"Project name: {project.Name}\n\n{(string.IsNullOrWhiteSpace(project.Description) ? "No description was provided." : project.Description.Trim())}",
            cancellationToken);
        var specification = await agents.GenerateInitialSpecificationAsync(
            project.Name,
            project.Description,
            null,
            null,
            cancellationToken);
        await usageCosts.RecordAsync(
            projectId,
            UsageCostTypes.InitialGeneration,
            "Drafted specification",
            specification.Usage.InputTokens,
            specification.Usage.OutputTokens,
            cancellationToken);

        var draft = ReviewOutcome.RenderDocument(specification.Document, specification.OpenQuestions);
        await SaySpecificationAsync(projectId, draft, cancellationToken);
        try
        {
            log?.Report(
                ProjectGenerationSteps.Specification,
                GenerationPhases.Reviewing,
                "Reviewer Agent",
                "Reviewer Agent is checking the specification.");
            var review = await agents.ReviewAsync(
                "specification",
                "Review this specification.",
                draft,
                cancellationToken);
            await usageCosts.RecordAsync(
                projectId,
                UsageCostTypes.InitialGeneration,
                "Reviewed specification",
                review.Usage.InputTokens,
                review.Usage.OutputTokens,
                cancellationToken);
            var comments = review.Response.Message;
            if (string.IsNullOrWhiteSpace(comments))
            {
                const string missingReview = "The reviewer returned no comments on the specification. The draft will be saved.";
                log?.Report(ProjectGenerationSteps.Specification, GenerationPhases.Reviewing, "Reviewer Agent", missingReview);
                await SayReviewAsync(projectId, missingReview, cancellationToken);
            }
            else if (!ReviewOutcome.IsApproved(comments))
            {
                log?.Report(ProjectGenerationSteps.Specification, GenerationPhases.Reviewing, "Reviewer Agent", comments);
                await SayReviewAsync(projectId, comments, cancellationToken);
                log?.Report(
                    ProjectGenerationSteps.Specification,
                    GenerationPhases.Revising,
                    "Specification Agent",
                    "Specification Agent is revising the specification.");
                try
                {
                    var revised = await agents.GenerateInitialSpecificationAsync(
                        project.Name,
                        project.Description,
                        comments,
                        draft,
                        cancellationToken);
                    await usageCosts.RecordAsync(
                        projectId,
                        UsageCostTypes.InitialGeneration,
                        "Revised specification",
                        revised.Usage.InputTokens,
                        revised.Usage.OutputTokens,
                        cancellationToken);
                    specification = revised;
                    await SaySpecificationAsync(
                        projectId,
                        ReviewOutcome.RenderDocument(revised.Document, revised.OpenQuestions),
                        cancellationToken);
                }
                catch (AgentsUnavailableException)
                {
                    const string failed = "I could not revise the specification, so the first draft will be saved.";
                    log?.Report(
                        ProjectGenerationSteps.Specification,
                        GenerationPhases.Revising,
                        "Specification Agent",
                        failed);
                    await SaySpecificationAsync(projectId, failed, cancellationToken);
                }
            }
            else
            {
                log?.Report(
                    ProjectGenerationSteps.Specification,
                    GenerationPhases.Reviewing,
                    "Reviewer Agent",
                    "Reviewer Agent approved the specification.");
                await SayReviewAsync(projectId, "Approved.", cancellationToken);
            }
        }
        catch (AgentsUnavailableException)
        {
            const string missed = "I could not check the specification. The first draft will be saved.";
            log?.Report(
                ProjectGenerationSteps.Specification,
                GenerationPhases.Reviewing,
                "Reviewer Agent",
                missed);
            await SayReviewAsync(projectId, missed, cancellationToken);
        }

        return await SaveSpecificationAsync(projectId, specification, log, cancellationToken);
    }

    private async Task<GenerateDocumentResult> SaveSpecificationAsync(
        int projectId,
        GeneratedSpecification specification,
        IGenerationLog? log,
        CancellationToken cancellationToken)
    {
        specification.Document.ChangedBy = "Specification Agent";
        var document = await documents.UpsertAsync(projectId, specification.Document, cancellationToken);
        if (document is null)
        {
            return new GenerateDocumentResult(DocumentRefinementStatus.ProjectNotFound, null);
        }

        await openQuestions.SyncAsync(projectId, specification.OpenQuestions, cancellationToken);
        log?.Report(
            ProjectGenerationSteps.Specification,
            GenerationPhases.Saved,
            "Specification Agent",
            "Saved the specification.");
        return new GenerateDocumentResult(DocumentRefinementStatus.Ok, document);
    }

    public async Task<DiscussOpenQuestionResult> DiscussOpenQuestionAsync(
        int projectId,
        string? question,
        CancellationToken cancellationToken)
    {
        var project = await projects.GetByIdAsync(projectId, cancellationToken);
        if (project is null)
        {
            return new DiscussOpenQuestionResult(DocumentRefinementStatus.ProjectNotFound, null);
        }

        var current = await documents.GetByProjectIdAsync(projectId, cancellationToken);
        if (current is null)
        {
            return new DiscussOpenQuestionResult(DocumentRefinementStatus.DocumentNotFound, null);
        }

        var stored = await openQuestions.ListAsync(projectId, cancellationToken) ?? [];
        var open = stored.Where(item => item.Status != OpenQuestionStatus.Resolved).ToList();
        if (open.Count == 0)
        {
            return new DiscussOpenQuestionResult(DocumentRefinementStatus.NoOpenQuestion, null);
        }

        var selected = string.IsNullOrWhiteSpace(question)
            ? open[0]
            : open.FirstOrDefault(item => OpenQuestionText.Same(item.Question, question));
        if (selected is null)
        {
            return new DiscussOpenQuestionResult(DocumentRefinementStatus.QuestionNotOpen, null);
        }

        var session = sessions.Get(projectId);
        if (session is not null && !OpenQuestionText.Same(session.Question, selected.Question))
        {
            await openQuestions.SetStatusAsync(
                projectId,
                session.Question,
                OpenQuestionStatus.Discussed,
                cancellationToken);
            stored = await openQuestions.ListAsync(projectId, cancellationToken) ?? stored;
        }

        sessions.Remove(projectId);
        var discussion = await agents.DiscussOpenQuestionAsync(
            projectId,
            selected.Question,
            ToRequest(current),
            Drafts(stored),
            [],
            null,
            [],
            cancellationToken);

        return await FinishAsync(projectId, current, discussion, null, null, introduce: true, cancellationToken);
    }

    public async Task<DiscussOpenQuestionResult> ReplyToDiscussionAsync(
        int projectId,
        string message,
        CancellationToken cancellationToken)
    {
        var session = sessions.Get(projectId);
        if (session is null)
        {
            return new DiscussOpenQuestionResult(DocumentRefinementStatus.NoActiveDiscussion, null);
        }

        var project = await projects.GetByIdAsync(projectId, cancellationToken);
        if (project is null)
        {
            return new DiscussOpenQuestionResult(DocumentRefinementStatus.ProjectNotFound, null);
        }

        var current = await documents.GetByProjectIdAsync(projectId, cancellationToken);
        if (current is null)
        {
            return new DiscussOpenQuestionResult(DocumentRefinementStatus.DocumentNotFound, null);
        }

        var stored = await openQuestions.ListAsync(projectId, cancellationToken) ?? [];
        var discussion = await agents.DiscussOpenQuestionAsync(
            projectId,
            session.Question,
            session.Document,
            Drafts(stored),
            session.Turns,
            message.Trim(),
            session.RaisedQuestions,
            cancellationToken);

        return await FinishAsync(
            projectId,
            current,
            discussion,
            session,
            message.Trim(),
            introduce: false,
            cancellationToken);
    }

    public DiscussionSessionResponse GetDiscussionSession(int projectId)
    {
        var session = sessions.Get(projectId);
        if (session is null)
        {
            return new DiscussionSessionResponse(string.Empty, false, []);
        }

        return new DiscussionSessionResponse(session.Question, true, session.VisibleMessages);
    }

    private async Task<DiscussOpenQuestionResult> FinishAsync(
        int projectId,
        DocumentResponse current,
        OpenQuestionAgentResult discussion,
        DiscussionSession? existing,
        string? userMessage,
        bool introduce,
        CancellationToken cancellationToken)
    {
        var discussionLabel = existing is null
            ? $"Discussion: {discussion.Question}"
            : $"Discussion continued: {discussion.Question}";
        var discussionCost = await usageCosts.RecordAsync(
            projectId,
            UsageCostTypes.Discussion,
            discussionLabel,
            discussion.DiscussionUsage.InputTokens,
            discussion.DiscussionUsage.OutputTokens,
            cancellationToken);
        var documentCost = 0m;
        if (!discussion.WaitingForUser)
        {
            documentCost = await usageCosts.RecordAsync(
                projectId,
                UsageCostTypes.DocumentUpdate,
                $"Updated specification after: {discussion.Question}",
                discussion.DocumentUpdateUsage.InputTokens,
                discussion.DocumentUpdateUsage.OutputTokens,
                cancellationToken);
        }

        var announcedCost = discussion.WaitingForUser
            ? (decimal?)null
            : (existing?.PendingCost ?? 0m) + discussionCost + documentCost;
        var messages = BuildMessages(discussion, introduce);
        await RecordDiscussionAsync(projectId, discussion.Question, userMessage, messages, cancellationToken);
        var saved = current;

        if (!SameDocument(current, discussion.Document))
        {
            discussion.Document.ChangedBy = discussion.WaitingForUser ? "Discussion" : "Specification Agent";
            var updated = await documents.UpsertAsync(projectId, discussion.Document, cancellationToken);
            if (updated is null)
            {
                return new DiscussOpenQuestionResult(DocumentRefinementStatus.ProjectNotFound, null);
            }

            saved = updated;
        }

        var questions = await openQuestions.SyncAsync(projectId, discussion.OpenQuestions, cancellationToken);

        if (discussion.WaitingForUser)
        {
            var visible = existing?.VisibleMessages.ToList() ?? [];
            if (!string.IsNullOrWhiteSpace(userMessage))
            {
                visible.Add(new DiscussResponse("You", "Owner", userMessage.Trim()));
            }

            visible.AddRange(messages);
            sessions.Save(projectId, new DiscussionSession
            {
                Question = discussion.Question,
                Document = discussion.Document,
                Turns = [.. existing?.Turns ?? [], .. discussion.Turns],
                RaisedQuestions = discussion.RaisedQuestions.ToList(),
                VisibleMessages = visible,
                PendingCost = (existing?.PendingCost ?? 0m) + discussionCost
            });
        }
        else
        {
            sessions.Remove(projectId);
        }

        return new DiscussOpenQuestionResult(
            DocumentRefinementStatus.Ok,
            new DiscussOpenQuestionResponse(
                discussion.Question,
                discussion.Rounds,
                discussion.StoppedBecause,
                discussion.WaitingForUser,
                messages,
                saved,
                questions,
                announcedCost));
    }

    private Task SaySpecificationAsync(int projectId, string body, CancellationToken cancellationToken) =>
        conversations.AppendAsync(
            projectId,
            AgentConversationTopics.BuildKey,
            AgentConversationTopics.BuildTopic,
            "Specification Agent",
            "Product Manager",
            body,
            cancellationToken);

    private Task SayReviewAsync(int projectId, string body, CancellationToken cancellationToken) =>
        conversations.AppendAsync(
            projectId,
            AgentConversationTopics.BuildKey,
            AgentConversationTopics.BuildTopic,
            "Reviewer Agent",
            "Reviewer",
            body,
            cancellationToken);

    private async Task RecordDiscussionAsync(
        int projectId,
        string question,
        string? userMessage,
        IReadOnlyList<DiscussResponse> messages,
        CancellationToken cancellationToken)
    {
        var key = AgentConversationTopics.QuestionKey(question);
        if (!string.IsNullOrWhiteSpace(userMessage))
        {
            await conversations.AppendAsync(
                projectId,
                key,
                question.Trim(),
                "You",
                "Owner",
                userMessage,
                cancellationToken);
        }

        foreach (var message in messages)
        {
            await conversations.AppendAsync(
                projectId,
                key,
                question.Trim(),
                message.Agent,
                message.Role,
                message.Message,
                cancellationToken);
        }
    }

    private static List<DiscussResponse> BuildMessages(OpenQuestionAgentResult discussion, bool introduce)
    {
        var messages = new List<DiscussResponse>();
        if (introduce)
        {
            messages.Add(new DiscussResponse(
                "Facilitator",
                "Discussion lead",
                $"Let's discuss this open question: {discussion.Question}"));
        }

        foreach (var turn in discussion.Turns)
        {
            if (turn.Decision is "user" or "blocked" || turn.Agent == "You")
            {
                continue;
            }

            messages.Add(new DiscussResponse(turn.Agent, turn.Role, turn.Message));
        }

        if (discussion.WaitingForUser)
        {
            messages.Add(new DiscussResponse("Facilitator", "Discussion lead", "Waiting for your answer."));
            return messages;
        }

        if (discussion.StoppedBecause == "blocked")
        {
            messages.Add(new DiscussResponse(
                "Facilitator",
                "Discussion lead",
                "You don't know the answer yet, so this question stays open. Choose another question whenever you want."));
        }
        else if (!string.IsNullOrWhiteSpace(discussion.Summary))
        {
            var reason = discussion.StoppedBecause == "no_progress"
                ? "The agents were not making progress, so the discussion stopped."
                : "The discussion reached the 5-round limit.";
            messages.Add(new DiscussResponse(
                "Facilitator",
                "Discussion lead",
                $"{reason}\n\n{discussion.Summary.Trim()}"));
        }

        if (discussion.AppliedDespiteReview)
        {
            messages.Add(new DiscussResponse(
                "Facilitator",
                "Discussion lead",
                "Changes were applied despite the review comments above."));
        }

        messages.Add(new DiscussResponse(
            "Specification Agent",
            "Product Manager",
            "I've updated the specification document."));
        return messages;
    }

    private static bool SameDocument(DocumentResponse current, DocumentRequest updated) =>
        SameText(current.Overview, updated.Overview)
        && SameText(current.ProblemStatement, updated.ProblemStatement)
        && SameText(current.TargetUsers, updated.TargetUsers)
        && SameText(current.InitialScope, updated.InitialScope)
        && SameText(current.UserFlow, updated.UserFlow)
        && SameText(current.Architecture, updated.Architecture)
        && SameText(current.EdgeCases, updated.EdgeCases)
        && SameText(current.NonFunctional, updated.NonFunctional);

    private static bool SameText(string? left, string? right) =>
        string.Equals((left ?? string.Empty).Trim(), (right ?? string.Empty).Trim(), StringComparison.Ordinal);

    private static List<OpenQuestionDraft> Drafts(IReadOnlyList<OpenQuestionResponse> questions) =>
        questions
            .Select(question => new OpenQuestionDraft(question.Question, question.Status))
            .ToList();

    private static DocumentRequest ToRequest(DocumentResponse document) =>
        new()
        {
            Overview = document.Overview,
            ProblemStatement = document.ProblemStatement,
            TargetUsers = document.TargetUsers,
            InitialScope = document.InitialScope,
            UserFlow = document.UserFlow,
            Architecture = document.Architecture,
            EdgeCases = document.EdgeCases,
            NonFunctional = document.NonFunctional
        };
}
