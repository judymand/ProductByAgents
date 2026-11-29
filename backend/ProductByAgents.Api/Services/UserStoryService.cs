using Microsoft.EntityFrameworkCore;
using ProductByAgents.Api.Data;
using ProductByAgents.Api.DTOs;
using ProductByAgents.Api.Models;

namespace ProductByAgents.Api.Services;

public class UserStoryService(AppDbContext db) : IUserStoryService
{
    public async Task<IReadOnlyList<UserStoryResponse>?> ListAsync(
        int projectId,
        CancellationToken cancellationToken)
    {
        if (!await ProjectExistsAsync(projectId, cancellationToken))
        {
            return null;
        }

        var stories = await db.UserStories
            .AsNoTracking()
            .Where(story => story.ProjectId == projectId)
            .OrderBy(story => story.CreatedAt)
            .ThenBy(story => story.Id)
            .ToListAsync(cancellationToken);

        return stories.Select(ToResponse).ToList();
    }

    public async Task<EntityResult<UserStoryResponse>> GetAsync(
        int projectId,
        int id,
        CancellationToken cancellationToken)
    {
        var story = await db.UserStories
            .AsNoTracking()
            .FirstOrDefaultAsync(story => story.Id == id && story.ProjectId == projectId, cancellationToken);

        if (story is not null)
        {
            return EntityResult<UserStoryResponse>.Ok(ToResponse(story));
        }

        return await MissingAsync<UserStoryResponse>(projectId, cancellationToken);
    }

    public async Task<EntityResult<UserStoryResponse>> CreateAsync(
        int projectId,
        UserStoryRequest request,
        CancellationToken cancellationToken)
    {
        if (!await ProjectExistsAsync(projectId, cancellationToken))
        {
            return EntityResult<UserStoryResponse>.ProjectNotFound();
        }

        var now = DateTime.UtcNow;
        var story = new UserStory
        {
            ProjectId = projectId,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim() ?? string.Empty,
            AcceptanceCriteria = request.AcceptanceCriteria?.Trim() ?? string.Empty,
            Status = UserStoryStatus.OrDefault(request.Status),
            CreatedAt = now,
            UpdatedAt = now
        };

        db.UserStories.Add(story);
        await db.SaveChangesAsync(cancellationToken);

        return EntityResult<UserStoryResponse>.Ok(ToResponse(story));
    }

    public async Task<IReadOnlyList<UserStoryResponse>?> CreateManyAsync(
        int projectId,
        IReadOnlyList<UserStoryRequest> requests,
        CancellationToken cancellationToken)
    {
        if (!await ProjectExistsAsync(projectId, cancellationToken))
        {
            return null;
        }

        var now = DateTime.UtcNow;
        var stories = requests.Select(request => new UserStory
        {
            ProjectId = projectId,
            Title = TrimTitle(request.Title),
            Description = request.Description?.Trim() ?? string.Empty,
            AcceptanceCriteria = request.AcceptanceCriteria?.Trim() ?? string.Empty,
            Status = UserStoryStatus.OrDefault(request.Status),
            CreatedAt = now,
            UpdatedAt = now
        }).Where(story => story.Title.Length > 0).ToList();

        if (stories.Count > 0)
        {
            db.UserStories.AddRange(stories);
            await db.SaveChangesAsync(cancellationToken);
        }

        return stories.Select(ToResponse).ToList();
    }

    public async Task<EntityResult<UserStoryResponse>> UpdateAsync(
        int projectId,
        int id,
        UserStoryRequest request,
        CancellationToken cancellationToken)
    {
        var story = await db.UserStories
            .FirstOrDefaultAsync(story => story.Id == id && story.ProjectId == projectId, cancellationToken);

        if (story is null)
        {
            return await MissingAsync<UserStoryResponse>(projectId, cancellationToken);
        }

        story.Title = request.Title.Trim();
        story.Description = request.Description?.Trim() ?? string.Empty;
        story.AcceptanceCriteria = request.AcceptanceCriteria?.Trim() ?? string.Empty;
        story.Status = UserStoryStatus.OrDefault(request.Status);
        story.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);

        return EntityResult<UserStoryResponse>.Ok(ToResponse(story));
    }

    public async Task<EntityStatus> DeleteAsync(int projectId, int id, CancellationToken cancellationToken)
    {
        var deleted = await db.UserStories
            .Where(story => story.Id == id && story.ProjectId == projectId)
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

    private async Task<EntityResult<T>> MissingAsync<T>(int projectId, CancellationToken cancellationToken) =>
        await ProjectExistsAsync(projectId, cancellationToken)
            ? EntityResult<T>.NotFound()
            : EntityResult<T>.ProjectNotFound();

    private static string TrimTitle(string title)
    {
        var trimmed = title.Trim();
        return trimmed.Length <= 200 ? trimmed : trimmed[..200].TrimEnd();
    }

    private static UserStoryResponse ToResponse(UserStory story) =>
        new(
            story.Id,
            story.ProjectId,
            story.Title,
            story.Description,
            story.AcceptanceCriteria,
            story.Status,
            story.CreatedAt,
            story.UpdatedAt);
}
