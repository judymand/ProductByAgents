using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ProductByAgents.Api.DTOs;
using ProductByAgents.Api.Models;

namespace ProductByAgents.Api.Services;

public class AgentClient(HttpClient http, ILogger<AgentClient> logger) : IAgentClient
{
    public async Task<AgentReply> DiscussAsync(int projectId, string message, CancellationToken cancellationToken)
    {
        var payload = new AgentDiscussPayload
        {
            ProjectId = projectId,
            Message = message,
            Context = null
        };

        try
        {
            using var response = await http.PostAsJsonAsync("discuss", payload, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Agents service returned {StatusCode} for project {ProjectId}.",
                    (int)response.StatusCode,
                    projectId);

                throw new AgentsUnavailableException(
                    "The agents service could not respond. Try again in a moment.",
                    StatusCodes.Status502BadGateway);
            }

            var body = await response.Content.ReadFromJsonAsync<DiscussBody>(cancellationToken);
            if (body is null || string.IsNullOrWhiteSpace(body.Message) || string.IsNullOrWhiteSpace(body.Agent))
            {
                throw new AgentsUnavailableException(
                    "The agents service returned an empty response.",
                    StatusCodes.Status502BadGateway);
            }

            return new AgentReply(
                new DiscussResponse(body.Agent.Trim(), body.Role?.Trim() ?? "Agent", body.Message.Trim()),
                ReadUsage(body.Usage));
        }
        catch (AgentsUnavailableException)
        {
            throw;
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Agents service returned an unreadable response for project {ProjectId}.", projectId);
            throw new AgentsUnavailableException(
                "The agents service returned an unexpected response.",
                StatusCodes.Status502BadGateway,
                ex);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Agents service is unreachable for project {ProjectId}.", projectId);
            throw Unavailable(ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Agents service timed out for project {ProjectId}.", projectId);
            throw Unavailable(ex);
        }
    }

    public Task<AgentGenerationResult<GeneratedRisk>> GenerateRisksAsync(
        string message,
        string? context,
        string? review,
        CancellationToken cancellationToken) =>
        PostListAsync<GeneratedRiskPayload, GeneratedRisk>(
            "risks/generate",
            message,
            context,
            review,
            "risks",
            MapRisk,
            cancellationToken);

    public Task<AgentGenerationResult<GeneratedDecision>> GenerateDecisionsAsync(
        string message,
        string? context,
        string? review,
        CancellationToken cancellationToken) =>
        PostListAsync<GeneratedDecisionPayload, GeneratedDecision>(
            "decisions/generate",
            message,
            context,
            review,
            "decisions",
            MapDecision,
            cancellationToken);

    public Task<AgentGenerationResult<string>> ResolveOpenQuestionsAsync(
        string message,
        string? context,
        CancellationToken cancellationToken) =>
        PostListAsync<string, string>(
            "open-questions/reconcile",
            message,
            context,
            null,
            "open questions",
            question => string.IsNullOrWhiteSpace(question) ? null : question.Trim(),
            cancellationToken);

    public Task<AgentGenerationResult<GeneratedUserStory>> GenerateUserStoriesAsync(
        string message,
        string? context,
        string? review,
        CancellationToken cancellationToken) =>
        PostListAsync<GeneratedUserStoryPayload, GeneratedUserStory>(
            "user-stories/generate",
            message,
            context,
            review,
            "user stories",
            MapUserStory,
            cancellationToken);

    public Task<AgentGenerationResult<GeneratedTask>> GenerateTasksAsync(
        string message,
        string? context,
        string? review,
        CancellationToken cancellationToken) =>
        PostListAsync<GeneratedTaskPayload, GeneratedTask>(
            "tasks/generate",
            message,
            context,
            review,
            "tasks",
            MapTask,
            cancellationToken);

    public async Task<AgentReply> ReviewAsync(
        string reviewType,
        string message,
        string? context,
        CancellationToken cancellationToken)
    {
        var payload = new ReviewPayload
        {
            ReviewType = reviewType,
            Message = message,
            Context = string.IsNullOrWhiteSpace(context) ? null : context.Trim()
        };

        try
        {
            using var response = await http.PostAsJsonAsync("reviews", payload, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var detail = await ReadErrorDetailAsync(response, cancellationToken);
                logger.LogWarning(
                    "Agents service returned {StatusCode} while reviewing {ReviewType}: {Detail}",
                    (int)response.StatusCode,
                    reviewType,
                    detail);
                throw new AgentsUnavailableException(
                    string.IsNullOrWhiteSpace(detail)
                        ? "The agents service could not review the draft."
                        : detail,
                    StatusCodes.Status502BadGateway);
            }

            var body = await response.Content.ReadFromJsonAsync<DiscussBody>(cancellationToken);
            if (body is null || string.IsNullOrWhiteSpace(body.Message))
            {
                throw new AgentsUnavailableException(
                    "The agents service returned an empty review.",
                    StatusCodes.Status502BadGateway);
            }

            return new AgentReply(
                new DiscussResponse(body.Agent?.Trim() ?? "Reviewer Agent", body.Role?.Trim() ?? "Reviewer", body.Message.Trim()),
                ReadUsage(body.Usage));
        }
        catch (AgentsUnavailableException)
        {
            throw;
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Agents service returned an unreadable review.");
            throw new AgentsUnavailableException(
                "The agents service returned an unexpected review.",
                StatusCodes.Status502BadGateway,
                ex);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Agents service is unreachable while reviewing a draft.");
            throw Unavailable(ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Agents service timed out while reviewing a draft.");
            throw Unavailable(ex);
        }
    }

    public async Task<SpecificationAlignment> SyncSpecificationAsync(
        string message,
        string? context,
        CancellationToken cancellationToken)
    {
        var payload = new AgentTurnPayload
        {
            Message = message,
            Context = string.IsNullOrWhiteSpace(context) ? null : context.Trim()
        };

        try
        {
            using var response = await http.PostAsJsonAsync("specifications/sync", payload, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var detail = await ReadErrorDetailAsync(response, cancellationToken);
                logger.LogWarning(
                    "Agents service returned {StatusCode} while aligning a specification: {Detail}",
                    (int)response.StatusCode,
                    detail);
                throw new AgentsUnavailableException(
                    string.IsNullOrWhiteSpace(detail)
                        ? "The agents service could not align the specification."
                        : detail,
                    StatusCodes.Status502BadGateway);
            }

            var body = await response.Content.ReadFromJsonAsync<SpecificationSyncBody>(cancellationToken);
            if (body is null)
            {
                throw new AgentsUnavailableException(
                    "The agents service returned an empty specification alignment.",
                    StatusCodes.Status502BadGateway);
            }

            return new SpecificationAlignment(
                TextOrNull(body.InitialScope),
                TextOrNull(body.UserFlow),
                TextOrNull(body.Architecture),
                TextOrNull(body.EdgeCases),
                ReadUsage(body.Usage));
        }
        catch (AgentsUnavailableException)
        {
            throw;
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Agents service returned an unreadable specification alignment.");
            throw new AgentsUnavailableException(
                "The agents service returned an unexpected specification alignment.",
                StatusCodes.Status502BadGateway,
                ex);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Agents service is unreachable while aligning a specification.");
            throw Unavailable(ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Agents service timed out while aligning a specification.");
            throw Unavailable(ex);
        }
    }

    public async Task<GeneratedSpecification> GenerateInitialSpecificationAsync(
        string name,
        string? description,
        string? review,
        string? previous,
        CancellationToken cancellationToken)
    {
        var payload = new SpecificationPayload
        {
            Name = name,
            Description = description ?? string.Empty,
            Review = string.IsNullOrWhiteSpace(review) ? null : review.Trim(),
            Previous = string.IsNullOrWhiteSpace(previous) ? null : previous.Trim()
        };

        try
        {
            using var response = await http.PostAsJsonAsync("specifications", payload, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Agents service returned {StatusCode} while generating a specification for {ProjectName}.",
                    (int)response.StatusCode,
                    name);

                throw new AgentsUnavailableException(
                    "The agents service could not generate a specification.",
                    StatusCodes.Status502BadGateway);
            }

            var body = await response.Content.ReadFromJsonAsync<SpecificationResult>(cancellationToken);
            var specification = body?.ToRequest();
            if (body is null || specification is null || body.OpenQuestions is null)
            {
                throw new AgentsUnavailableException(
                    "The agents service returned an empty specification.",
                    StatusCodes.Status502BadGateway);
            }

            return new GeneratedSpecification(specification, ReadQuestions(body.OpenQuestions), ReadUsage(body.Usage));
        }
        catch (AgentsUnavailableException)
        {
            throw;
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Agents service returned an unreadable specification for {ProjectName}.", name);
            throw new AgentsUnavailableException(
                "The agents service returned an unexpected specification.",
                StatusCodes.Status502BadGateway,
                ex);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Agents service is unreachable while generating a specification for {ProjectName}.", name);
            throw Unavailable(ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Agents service timed out while generating a specification for {ProjectName}.", name);
            throw Unavailable(ex);
        }
    }

    public async Task<OpenQuestionAgentResult> DiscussOpenQuestionAsync(
        int projectId,
        string question,
        DocumentRequest document,
        IReadOnlyList<OpenQuestionDraft> openQuestions,
        IReadOnlyList<DiscussionTurnRecord> transcript,
        string? userMessage,
        IReadOnlyList<string> raisedQuestions,
        CancellationToken cancellationToken)
    {
        var payload = new OpenQuestionPayload
        {
            ProjectId = projectId,
            Question = question,
            UserMessage = string.IsNullOrWhiteSpace(userMessage) ? null : userMessage.Trim(),
            RaisedQuestions = raisedQuestions.ToList(),
            OpenQuestions = openQuestions.Select(item => new OpenQuestionItemResult
            {
                Question = item.Question,
                Status = item.Status
            }).ToList(),
            Transcript = transcript.Select(turn => new TranscriptTurnPayload
            {
                Agent = turn.Agent,
                Role = turn.Role,
                Message = turn.Message,
                Decision = string.IsNullOrWhiteSpace(turn.Decision) ? "continue" : turn.Decision
            }).ToList(),
            Document = new DocumentContextPayload
            {
                Overview = document.Overview ?? string.Empty,
                ProblemStatement = document.ProblemStatement ?? string.Empty,
                TargetUsers = document.TargetUsers ?? string.Empty,
                InitialScope = document.InitialScope ?? string.Empty,
                UserFlow = document.UserFlow ?? string.Empty,
                Architecture = document.Architecture ?? string.Empty,
                EdgeCases = document.EdgeCases ?? string.Empty,
                NonFunctional = document.NonFunctional ?? string.Empty
            }
        };

        try
        {
            using var response = await http.PostAsJsonAsync("discussions/open-question", payload, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var detail = await ReadErrorDetailAsync(response, cancellationToken);
                logger.LogWarning(
                    "Agents service returned {StatusCode} while discussing an open question for project {ProjectId}: {Detail}",
                    (int)response.StatusCode,
                    projectId,
                    detail);

                throw new AgentsUnavailableException(
                    string.IsNullOrWhiteSpace(detail)
                        ? "The agents service could not discuss the open question."
                        : detail,
                    StatusCodes.Status502BadGateway);
            }

            var body = await response.Content.ReadFromJsonAsync<OpenQuestionAgentResponse>(cancellationToken);
            var specification = body?.Document?.ToRequest();
            var turns = body?.Messages ?? [];
            if (body is null
                || specification is null
                || body.Document?.OpenQuestions is null
                || turns.Any(message =>
                    string.IsNullOrWhiteSpace(message.Message) || string.IsNullOrWhiteSpace(message.Agent)))
            {
                throw new AgentsUnavailableException(
                    "The agents service returned an incomplete discussion.",
                    StatusCodes.Status502BadGateway);
            }

            var waiting = body.WaitingForUser
                || string.Equals(body.StoppedBecause, "awaiting_user", StringComparison.OrdinalIgnoreCase);
            if (!waiting && turns.Count == 0 && string.IsNullOrWhiteSpace(userMessage))
            {
                throw new AgentsUnavailableException(
                    "The agents service returned an incomplete discussion.",
                    StatusCodes.Status502BadGateway);
            }

            return new OpenQuestionAgentResult(
                string.IsNullOrWhiteSpace(body.Question) ? question : body.Question.Trim(),
                body.Rounds > 0 ? body.Rounds : turns.Count,
                string.IsNullOrWhiteSpace(body.StoppedBecause) ? "max_rounds" : body.StoppedBecause.Trim(),
                body.Summary?.Trim() ?? string.Empty,
                waiting,
                turns.Select(message => new DiscussionTurnRecord(
                    message.Agent!.Trim(),
                    string.IsNullOrWhiteSpace(message.Role) ? "Agent" : message.Role.Trim(),
                    message.Message!.Trim(),
                    string.IsNullOrWhiteSpace(message.Decision) ? "continue" : message.Decision.Trim())).ToList(),
                body.RaisedQuestions?.Where(item => !string.IsNullOrWhiteSpace(item)).Select(item => item.Trim()).ToList()
                    ?? [],
                specification,
                ReadQuestions(body.Document!.OpenQuestions!),
                ReadUsage(body.DiscussionUsage),
                ReadUsage(body.DocumentUpdateUsage),
                body.AppliedDespiteReview);
        }
        catch (AgentsUnavailableException)
        {
            throw;
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Agents service returned an unreadable discussion for project {ProjectId}.", projectId);
            throw new AgentsUnavailableException(
                "The agents service returned an unexpected discussion.",
                StatusCodes.Status502BadGateway,
                ex);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Agents service is unreachable while discussing a question for project {ProjectId}.", projectId);
            throw Unavailable(ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Agents service timed out while discussing a question for project {ProjectId}.", projectId);
            throw Unavailable(ex);
        }
    }

    private async Task<AgentGenerationResult<TResult>> PostListAsync<TPayload, TResult>(
        string path,
        string message,
        string? context,
        string? review,
        string label,
        Func<TPayload, TResult?> map,
        CancellationToken cancellationToken)
    {
        var payload = new AgentTurnPayload
        {
            Message = message,
            Context = string.IsNullOrWhiteSpace(context) ? null : context.Trim(),
            Review = string.IsNullOrWhiteSpace(review) ? null : review.Trim()
        };

        try
        {
            using var response = await http.PostAsJsonAsync(path, payload, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var detail = await ReadErrorDetailAsync(response, cancellationToken);
                logger.LogWarning(
                    "Agents service returned {StatusCode} while generating {Label}: {Detail}",
                    (int)response.StatusCode,
                    label,
                    detail);
                throw new AgentsUnavailableException(
                    string.IsNullOrWhiteSpace(detail)
                        ? $"The agents service could not generate {label}."
                        : detail,
                    StatusCodes.Status502BadGateway);
            }

            var body = await response.Content.ReadFromJsonAsync<GeneratedListBody<TPayload>>(cancellationToken);
            if (body?.Items is null)
            {
                throw new AgentsUnavailableException(
                    $"The agents service returned an unreadable {label} list.",
                    StatusCodes.Status502BadGateway);
            }

            var results = new List<TResult>(body.Items.Count);
            foreach (var item in body.Items)
            {
                var mapped = map(item);
                if (mapped is null)
                {
                    continue;
                }

                results.Add(mapped);
            }

            if (results.Count == 0 && body.Items.Count > 0)
            {
                throw new AgentsUnavailableException(
                    $"The agents service returned an incomplete {label} list.",
                    StatusCodes.Status502BadGateway);
            }

            return new AgentGenerationResult<TResult>(results, ReadUsage(body.Usage));
        }
        catch (AgentsUnavailableException)
        {
            throw;
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Agents service returned an unreadable {Label} list.", label);
            throw new AgentsUnavailableException(
                $"The agents service returned an unexpected {label} list.",
                StatusCodes.Status502BadGateway,
                ex);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Agents service is unreachable while generating {Label}.", label);
            throw Unavailable(ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Agents service timed out while generating {Label}.", label);
            throw Unavailable(ex);
        }
    }

    private static GeneratedRisk? MapRisk(GeneratedRiskPayload item)
    {
        var title = item.Title?.Trim();
        var description = item.Description?.Trim();
        var impact = item.Impact?.Trim();
        var mitigation = item.Mitigation?.Trim();
        var severity = RiskSeverity.Canonical(item.Severity);
        if (string.IsNullOrWhiteSpace(title)
            || string.IsNullOrWhiteSpace(description)
            || string.IsNullOrWhiteSpace(impact)
            || string.IsNullOrWhiteSpace(mitigation)
            || severity is null)
        {
            return null;
        }

        return new GeneratedRisk(title, description, impact, severity, mitigation);
    }

    private static GeneratedDecision? MapDecision(GeneratedDecisionPayload item)
    {
        var title = item.Title?.Trim();
        var status = DecisionStatus.Canonical(item.Status);
        if (string.IsNullOrWhiteSpace(title) || status is null)
        {
            return null;
        }

        return new GeneratedDecision(title, item.Description?.Trim() ?? string.Empty, status);
    }

    private static GeneratedUserStory? MapUserStory(GeneratedUserStoryPayload item)
    {
        var title = item.Title?.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            return null;
        }

        return new GeneratedUserStory(
            title,
            item.Description?.Trim() ?? string.Empty,
            item.AcceptanceCriteria?.Trim() ?? string.Empty);
    }

    private static GeneratedTask? MapTask(GeneratedTaskPayload item)
    {
        var title = item.Title?.Trim();
        if (string.IsNullOrWhiteSpace(title) || item.Estimate is null or < 0)
        {
            return null;
        }

        return new GeneratedTask(
            title,
            item.Description?.Trim() ?? string.Empty,
            item.Estimate.Value,
            item.UserStoryTitle?.Trim() ?? string.Empty);
    }

    private static LlmUsage ReadUsage(TokenUsageBody? usage) =>
        new(Math.Max(usage?.InputTokens ?? 0, 0), Math.Max(usage?.OutputTokens ?? 0, 0));

    private static List<OpenQuestionDraft> ReadQuestions(List<OpenQuestionItemResult> questions) =>
        questions
            .Where(item => !string.IsNullOrWhiteSpace(item.Question))
            .Select(item => new OpenQuestionDraft(item.Question!.Trim(), OpenQuestionStatus.Normalize(item.Status)))
            .ToList();

    private static async Task<string?> ReadErrorDetailAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var body = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            if (body.ValueKind == JsonValueKind.Object
                && body.TryGetProperty("detail", out var detail)
                && detail.ValueKind == JsonValueKind.String)
            {
                var text = detail.GetString()?.Trim();
                return string.IsNullOrWhiteSpace(text) ? null : text;
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    private static AgentsUnavailableException Unavailable(Exception exception) =>
        new(
            "The agents service is unavailable. Start it at http://localhost:8000 and try again.",
            StatusCodes.Status503ServiceUnavailable,
            exception);

    private sealed class TokenUsageBody
    {
        public int InputTokens { get; init; }

        public int OutputTokens { get; init; }
    }

    private sealed class GeneratedListBody<T>
    {
        public List<T>? Items { get; init; }

        public TokenUsageBody? Usage { get; init; }
    }

    private sealed class DiscussBody
    {
        public string? Agent { get; init; }

        public string? Role { get; init; }

        public string? Message { get; init; }

        public TokenUsageBody? Usage { get; init; }
    }

    private sealed class AgentTurnPayload
    {
        [JsonPropertyName("message")]
        public string Message { get; init; } = string.Empty;

        [JsonPropertyName("context")]
        public string? Context { get; init; }

        [JsonPropertyName("review")]
        public string? Review { get; init; }
    }

    private sealed class ReviewPayload
    {
        [JsonPropertyName("review_type")]
        public string ReviewType { get; init; } = string.Empty;

        [JsonPropertyName("message")]
        public string Message { get; init; } = string.Empty;

        [JsonPropertyName("context")]
        public string? Context { get; init; }
    }

    private sealed class GeneratedRiskPayload
    {
        public string? Title { get; init; }

        public string? Description { get; init; }

        public string? Impact { get; init; }

        public string? Severity { get; init; }

        public string? Mitigation { get; init; }
    }

    private sealed class GeneratedDecisionPayload
    {
        public string? Title { get; init; }

        public string? Description { get; init; }

        public string? Status { get; init; }
    }

    private sealed class GeneratedUserStoryPayload
    {
        public string? Title { get; init; }

        public string? Description { get; init; }

        public string? AcceptanceCriteria { get; init; }
    }

    private sealed class GeneratedTaskPayload
    {
        public string? Title { get; init; }

        public string? Description { get; init; }

        public decimal? Estimate { get; init; }

        public string? UserStoryTitle { get; init; }
    }

    private sealed class AgentDiscussPayload
    {
        [JsonPropertyName("project_id")]
        public int ProjectId { get; init; }

        [JsonPropertyName("message")]
        public string Message { get; init; } = string.Empty;

        [JsonPropertyName("context")]
        public string? Context { get; init; }
    }

    private sealed class SpecificationPayload
    {
        [JsonPropertyName("name")]
        public string Name { get; init; } = string.Empty;

        [JsonPropertyName("description")]
        public string Description { get; init; } = string.Empty;

        [JsonPropertyName("review")]
        public string? Review { get; init; }

        [JsonPropertyName("previous")]
        public string? Previous { get; init; }
    }

    private sealed class DocumentContextPayload
    {
        [JsonPropertyName("overview")]
        public string Overview { get; init; } = string.Empty;

        [JsonPropertyName("problemStatement")]
        public string ProblemStatement { get; init; } = string.Empty;

        [JsonPropertyName("targetUsers")]
        public string TargetUsers { get; init; } = string.Empty;

        [JsonPropertyName("initialScope")]
        public string InitialScope { get; init; } = string.Empty;

        [JsonPropertyName("userFlow")]
        public string UserFlow { get; init; } = string.Empty;

        [JsonPropertyName("architecture")]
        public string Architecture { get; init; } = string.Empty;

        [JsonPropertyName("edgeCases")]
        public string EdgeCases { get; init; } = string.Empty;

        [JsonPropertyName("nonFunctional")]
        public string NonFunctional { get; init; } = string.Empty;
    }

    private sealed class OpenQuestionPayload
    {
        [JsonPropertyName("project_id")]
        public int ProjectId { get; init; }

        [JsonPropertyName("question")]
        public string Question { get; init; } = string.Empty;

        [JsonPropertyName("user_message")]
        public string? UserMessage { get; init; }

        [JsonPropertyName("raised_questions")]
        public List<string> RaisedQuestions { get; init; } = [];

        [JsonPropertyName("open_questions")]
        public List<OpenQuestionItemResult> OpenQuestions { get; init; } = [];

        [JsonPropertyName("transcript")]
        public List<TranscriptTurnPayload> Transcript { get; init; } = [];

        [JsonPropertyName("document")]
        public DocumentContextPayload Document { get; init; } = new();
    }

    private sealed class TranscriptTurnPayload
    {
        [JsonPropertyName("agent")]
        public string Agent { get; init; } = string.Empty;

        [JsonPropertyName("role")]
        public string Role { get; init; } = string.Empty;

        [JsonPropertyName("message")]
        public string Message { get; init; } = string.Empty;

        [JsonPropertyName("decision")]
        public string Decision { get; init; } = "continue";
    }

    private sealed class OpenQuestionAgentResponse
    {
        public string? Question { get; init; }

        public int Rounds { get; init; }

        public string? StoppedBecause { get; init; }

        public bool WaitingForUser { get; init; }

        public string? Summary { get; init; }

        public List<string>? RaisedQuestions { get; init; }

        public List<DiscussionMessagePayload>? Messages { get; init; }

        public SpecificationResult? Document { get; init; }

        public TokenUsageBody? DiscussionUsage { get; init; }

        public TokenUsageBody? DocumentUpdateUsage { get; init; }

        public bool AppliedDespiteReview { get; init; }
    }

    private sealed class DiscussionMessagePayload
    {
        public string? Agent { get; init; }

        public string? Role { get; init; }

        public string? Message { get; init; }

        public string? Decision { get; init; }
    }

    private static string? TextOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed class SpecificationSyncBody
    {
        public string? InitialScope { get; init; }

        public string? UserFlow { get; init; }

        public string? Architecture { get; init; }

        public string? EdgeCases { get; init; }

        public TokenUsageBody? Usage { get; init; }
    }

    private sealed class SpecificationResult
    {
        public string? Overview { get; init; }

        public string? ProblemStatement { get; init; }

        public string? TargetUsers { get; init; }

        public string? InitialScope { get; init; }

        public List<OpenQuestionItemResult>? OpenQuestions { get; init; }

        public string? UserFlow { get; init; }

        public string? Architecture { get; init; }

        public string? EdgeCases { get; init; }

        public string? NonFunctional { get; init; }

        public TokenUsageBody? Usage { get; init; }

        public DocumentRequest? ToRequest()
        {
            var request = new DocumentRequest
            {
                Overview = Text(Overview),
                ProblemStatement = Text(ProblemStatement),
                TargetUsers = Text(TargetUsers),
                InitialScope = Text(InitialScope),
                UserFlow = Text(UserFlow),
                Architecture = Text(Architecture),
                EdgeCases = Text(EdgeCases),
                NonFunctional = Text(NonFunctional)
            };

            var hasContent = request.Overview is not null
                || request.ProblemStatement is not null
                || request.TargetUsers is not null
                || request.InitialScope is not null
                || request.UserFlow is not null
                || request.Architecture is not null
                || request.EdgeCases is not null
                || request.NonFunctional is not null;

            return hasContent ? request : null;
        }

        private static string? Text(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private sealed class OpenQuestionItemResult
    {
        public string? Question { get; init; }

        public string? Status { get; init; }
    }
}
