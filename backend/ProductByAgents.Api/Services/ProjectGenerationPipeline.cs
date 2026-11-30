using System.Collections.Concurrent;
using ProductByAgents.Api.DTOs;

namespace ProductByAgents.Api.Services;

public class ProjectGenerationPipeline(
    IServiceScopeFactory scopes,
    IHostApplicationLifetime lifetime,
    ILogger<ProjectGenerationPipeline> logger) : IProjectGenerationPipeline
{
    private readonly ConcurrentDictionary<int, GenerationRun> runs = new();

    public void Start(int projectId)
    {
        var run = new GenerationRun(ProjectGenerationSteps.Specification);
        runs[projectId] = run;
        _ = RunAsync(projectId, run);
    }

    public void CompleteWithSpecificationFailure(int projectId)
    {
        var run = new GenerationRun(ProjectGenerationSteps.Complete);
        run.AddError("The specification could not be generated. Later items were not generated.");
        run.Finish();
        runs[projectId] = run;
    }

    public ProjectGenerationStatus? GetStatus(int projectId)
    {
        return runs.TryGetValue(projectId, out var run) ? run.Snapshot() : null;
    }

    private async Task RunAsync(int projectId, GenerationRun run)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var artifacts = scope.ServiceProvider.GetRequiredService<IArtifactGenerationService>();
            var refinement = scope.ServiceProvider.GetRequiredService<IDocumentRefinementService>();
            var stories = scope.ServiceProvider.GetRequiredService<IUserStoryService>();
            var cancellationToken = lifetime.ApplicationStopping;

            if (!await RunSpecificationAsync(projectId, run, refinement, cancellationToken))
            {
                run.Finish();
                return;
            }

            await RunStepAsync(
                projectId,
                run,
                ProjectGenerationSteps.Decisions,
                "Decisions",
                () => artifacts.GenerateDecisionsAsync(projectId, cancellationToken, run));

            await RunStepAsync(
                projectId,
                run,
                ProjectGenerationSteps.OpenQuestions,
                "Open questions",
                () => artifacts.ResolveAnsweredQuestionsAsync(projectId, cancellationToken, run));

            await RunStepAsync(
                projectId,
                run,
                ProjectGenerationSteps.UserStories,
                "User stories",
                () => artifacts.GenerateUserStoriesAsync(projectId, cancellationToken, run));

            if (await HasUserStoriesAsync(projectId, stories, cancellationToken))
            {
                await RunStepAsync(
                    projectId,
                    run,
                    ProjectGenerationSteps.Tasks,
                    "Tasks",
                    () => artifacts.GenerateTasksAsync(projectId, cancellationToken, run));
            }
            else
            {
                logger.LogWarning(
                    "Skipping task generation for project {ProjectId} because no user stories exist.",
                    projectId);
                run.AddError("Tasks were skipped because no user stories exist.");
            }

            await RunStepAsync(
                projectId,
                run,
                ProjectGenerationSteps.Risks,
                "Risks",
                () => artifacts.GenerateRisksAsync(projectId, cancellationToken, run));

            await RunStepAsync(
                projectId,
                run,
                ProjectGenerationSteps.SpecificationSync,
                "Specification sync",
                () => artifacts.SyncSpecificationAsync(projectId, cancellationToken, run));

            run.Finish();
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning(
                "Generation for project {ProjectId} stopped because the application is shutting down.",
                projectId);
            run.AddError("Generation stopped before it finished.");
            run.Finish();
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Generation for project {ProjectId} stopped unexpectedly.",
                projectId);
            run.AddError("Generation stopped before it finished.");
            run.Finish();
        }
    }

    private async Task<bool> RunSpecificationAsync(
        int projectId,
        GenerationRun run,
        IDocumentRefinementService refinement,
        CancellationToken cancellationToken)
    {
        run.SetStep(ProjectGenerationSteps.Specification);
        try
        {
            var result = await refinement.GenerateInitialAsync(projectId, cancellationToken, run);
            if (result.Status is DocumentRefinementStatus.Ok or DocumentRefinementStatus.DocumentAlreadyExists)
            {
                return true;
            }

            logger.LogWarning(
                "The specification was not generated for project {ProjectId} ({Status}).",
                projectId,
                result.Status);
            run.AddError("The specification could not be generated. Later items were not generated.");
            return false;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(
                exception,
                "The specification was not generated for project {ProjectId}.",
                projectId);
            run.AddError("The specification could not be generated. Later items were not generated.");
            return false;
        }
    }

    private async Task RunStepAsync<T>(
        int projectId,
        GenerationRun run,
        string step,
        string label,
        Func<Task<IReadOnlyList<T>?>> action)
    {
        run.SetStep(step);
        try
        {
            var created = await action();
            if (created is null)
            {
                logger.LogWarning(
                    "{Label} were not generated for project {ProjectId} because the project was missing.",
                    label,
                    projectId);
                run.AddError($"{label} could not be generated.");
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(
                exception,
                "{Label} were not generated for project {ProjectId}.",
                label,
                projectId);
            run.AddError($"{label} could not be generated.");
        }
    }

    private async Task<bool> HasUserStoriesAsync(
        int projectId,
        IUserStoryService stories,
        CancellationToken cancellationToken)
    {
        try
        {
            var existing = await stories.ListAsync(projectId, cancellationToken);
            return existing is { Count: > 0 };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(
                exception,
                "User stories for project {ProjectId} could not be read before task generation.",
                projectId);
            return false;
        }
    }

    private sealed class GenerationRun(string initialStep) : IGenerationLog
    {
        private readonly Lock gate = new();
        private readonly List<string> errors = [];
        private readonly List<GenerationEvent> events = [];
        private string currentStep = initialStep;
        private string currentPhase = GenerationPhases.Drafting;
        private bool finished;

        public void Report(string step, string phase, string actor, string message)
        {
            lock (gate)
            {
                currentStep = step;
                currentPhase = phase;
                events.Add(new GenerationEvent(step, phase, actor, message));
            }
        }

        public void SetStep(string value)
        {
            lock (gate)
            {
                currentStep = value;
                currentPhase = GenerationPhases.Drafting;
            }
        }

        public void AddError(string error)
        {
            lock (gate)
            {
                errors.Add(error);
            }
        }

        public void Finish()
        {
            lock (gate)
            {
                currentStep = ProjectGenerationSteps.Complete;
                currentPhase = ProjectGenerationSteps.Complete;
                finished = true;
            }
        }

        public ProjectGenerationStatus Snapshot()
        {
            lock (gate)
            {
                return new ProjectGenerationStatus(
                    currentStep,
                    currentPhase,
                    finished,
                    errors.ToArray(),
                    events.ToArray());
            }
        }
    }
}
