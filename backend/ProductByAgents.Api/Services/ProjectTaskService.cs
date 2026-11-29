using Microsoft.EntityFrameworkCore;
using ProductByAgents.Api.Data;
using ProductByAgents.Api.DTOs;
using ProductByAgents.Api.Models;

namespace ProductByAgents.Api.Services;

public class ProjectTaskService(AppDbContext db) : IProjectTaskService
{
    public async Task<IReadOnlyList<TaskResponse>?> ListAsync(
        int projectId,
        CancellationToken cancellationToken)
    {
        if (!await ProjectExistsAsync(projectId, cancellationToken))
        {
            return null;
        }

        var tasks = await db.Tasks
            .AsNoTracking()
            .Where(item => item.ProjectId == projectId)
            .OrderBy(item => item.CreatedAt)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);

        return tasks.Select(ToResponse).ToList();
    }

    public async Task<EntityResult<TaskResponse>> GetAsync(
        int projectId,
        int id,
        CancellationToken cancellationToken)
    {
        var item = await db.Tasks
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id && item.ProjectId == projectId, cancellationToken);

        if (item is not null)
        {
            return EntityResult<TaskResponse>.Ok(ToResponse(item));
        }

        return await MissingAsync(projectId, cancellationToken);
    }

    public async Task<EntityResult<TaskResponse>> CreateAsync(
        int projectId,
        TaskRequest request,
        CancellationToken cancellationToken)
    {
        if (!await ProjectExistsAsync(projectId, cancellationToken))
        {
            return EntityResult<TaskResponse>.ProjectNotFound();
        }

        if (!await UserStoryBelongsToProjectAsync(projectId, request.UserStoryId, cancellationToken))
        {
            return EntityResult<TaskResponse>.InvalidUserStory();
        }

        var now = DateTime.UtcNow;
        var item = new ProjectTask
        {
            ProjectId = projectId,
            UserStoryId = request.UserStoryId,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim() ?? string.Empty,
            Status = ProjectTaskStatus.OrDefault(request.Status),
            Estimate = request.Estimate,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Tasks.Add(item);
        await db.SaveChangesAsync(cancellationToken);

        return EntityResult<TaskResponse>.Ok(ToResponse(item));
    }

    public async Task<IReadOnlyList<TaskResponse>?> CreateManyAsync(
        int projectId,
        IReadOnlyList<TaskRequest> requests,
        CancellationToken cancellationToken)
    {
        if (!await ProjectExistsAsync(projectId, cancellationToken))
        {
            return null;
        }

        var allowedStoryIds = (await db.UserStories
            .AsNoTracking()
            .Where(story => story.ProjectId == projectId)
            .Select(story => story.Id)
            .ToListAsync(cancellationToken)).ToHashSet();
        var now = DateTime.UtcNow;
        var items = new List<ProjectTask>();
        foreach (var request in requests)
        {
            var title = TrimTitle(request.Title);
            if (title.Length == 0)
            {
                continue;
            }

            if (request.UserStoryId is int storyId && !allowedStoryIds.Contains(storyId))
            {
                continue;
            }

            items.Add(new ProjectTask
            {
                ProjectId = projectId,
                UserStoryId = request.UserStoryId,
                Title = title,
                Description = request.Description?.Trim() ?? string.Empty,
                Status = ProjectTaskStatus.OrDefault(request.Status),
                Estimate = request.Estimate is < 0 ? null : request.Estimate,
                CreatedAt = now,
                UpdatedAt = now
            });
        }

        if (items.Count > 0)
        {
            db.Tasks.AddRange(items);
            await db.SaveChangesAsync(cancellationToken);
        }

        return items.Select(ToResponse).ToList();
    }

    public async Task<EntityResult<TaskResponse>> UpdateAsync(
        int projectId,
        int id,
        TaskRequest request,
        CancellationToken cancellationToken)
    {
        var item = await db.Tasks
            .FirstOrDefaultAsync(item => item.Id == id && item.ProjectId == projectId, cancellationToken);

        if (item is null)
        {
            return await MissingAsync(projectId, cancellationToken);
        }

        if (!await UserStoryBelongsToProjectAsync(projectId, request.UserStoryId, cancellationToken))
        {
            return EntityResult<TaskResponse>.InvalidUserStory();
        }

        item.UserStoryId = request.UserStoryId;
        item.Title = request.Title.Trim();
        item.Description = request.Description?.Trim() ?? string.Empty;
        item.Status = ProjectTaskStatus.OrDefault(request.Status);
        item.Estimate = request.Estimate;
        item.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);

        return EntityResult<TaskResponse>.Ok(ToResponse(item));
    }

    public async Task<EntityStatus> DeleteAsync(int projectId, int id, CancellationToken cancellationToken)
    {
        var deleted = await db.Tasks
            .Where(item => item.Id == id && item.ProjectId == projectId)
            .ExecuteDeleteAsync(cancellationToken);

        if (deleted > 0)
        {
            return EntityStatus.Ok;
        }

        return await ProjectExistsAsync(projectId, cancellationToken)
            ? EntityStatus.NotFound
            : EntityStatus.ProjectNotFound;
    }

    private async Task<bool> ProjectExistsAsync(int projectId, CancellationToken cancellationToken) =>
        await db.Projects.AsNoTracking().AnyAsync(project => project.Id == projectId, cancellationToken);

    private async Task<bool> UserStoryBelongsToProjectAsync(
        int projectId,
        int? userStoryId,
        CancellationToken cancellationToken)
    {
        if (userStoryId is null)
        {
            return true;
        }

        return await db.UserStories
            .AsNoTracking()
            .AnyAsync(story => story.Id == userStoryId && story.ProjectId == projectId, cancellationToken);
    }

    private async Task<EntityResult<TaskResponse>> MissingAsync(int projectId, CancellationToken cancellationToken) =>
        await ProjectExistsAsync(projectId, cancellationToken)
            ? EntityResult<TaskResponse>.NotFound()
            : EntityResult<TaskResponse>.ProjectNotFound();

    private static string TrimTitle(string title)
    {
        var trimmed = title.Trim();
        return trimmed.Length <= 200 ? trimmed : trimmed[..200].TrimEnd();
    }

    private static TaskResponse ToResponse(ProjectTask item) =>
        new(
            item.Id,
            item.ProjectId,
            item.UserStoryId,
            item.Title,
            item.Description,
            item.Status,
            item.Estimate,
            item.CreatedAt,
            item.UpdatedAt);
}
