using Microsoft.EntityFrameworkCore;
using ProductByAgents.Api.Data;
using ProductByAgents.Api.DTOs;
using ProductByAgents.Api.Models;

namespace ProductByAgents.Api.Services;

public class DecisionService(AppDbContext db) : IDecisionService
{
    public async Task<IReadOnlyList<DecisionResponse>?> ListAsync(
        int projectId,
        CancellationToken cancellationToken)
    {
        if (!await ProjectExistsAsync(projectId, cancellationToken))
        {
            return null;
        }

        var decisions = await db.Decisions
            .AsNoTracking()
            .Where(decision => decision.ProjectId == projectId)
            .OrderBy(decision => decision.CreatedAt)
            .ThenBy(decision => decision.Id)
            .ToListAsync(cancellationToken);

        return decisions.Select(ToResponse).ToList();
    }

    public async Task<EntityResult<DecisionResponse>> GetAsync(
        int projectId,
        int id,
        CancellationToken cancellationToken)
    {
        var decision = await db.Decisions
            .AsNoTracking()
            .FirstOrDefaultAsync(
                decision => decision.Id == id && decision.ProjectId == projectId,
                cancellationToken);

        if (decision is not null)
        {
            return EntityResult<DecisionResponse>.Ok(ToResponse(decision));
        }

        return await MissingAsync(projectId, cancellationToken);
    }

    public async Task<EntityResult<DecisionResponse>> CreateAsync(
        int projectId,
        DecisionRequest request,
        CancellationToken cancellationToken)
    {
        if (!await ProjectExistsAsync(projectId, cancellationToken))
        {
            return EntityResult<DecisionResponse>.ProjectNotFound();
        }

        var now = DateTime.UtcNow;
        var decision = new Decision
        {
            ProjectId = projectId,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim() ?? string.Empty,
            Status = DecisionStatus.OrDefault(request.Status),
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Decisions.Add(decision);
        await db.SaveChangesAsync(cancellationToken);

        return EntityResult<DecisionResponse>.Ok(ToResponse(decision));
    }

    public async Task<IReadOnlyList<DecisionResponse>?> CreateManyAsync(
        int projectId,
        IReadOnlyList<DecisionRequest> requests,
        CancellationToken cancellationToken)
    {
        if (!await ProjectExistsAsync(projectId, cancellationToken))
        {
            return null;
        }

        var now = DateTime.UtcNow;
        var decisions = requests.Select(request => new Decision
        {
            ProjectId = projectId,
            Title = TrimTitle(request.Title),
            Description = request.Description?.Trim() ?? string.Empty,
            Status = DecisionStatus.OrDefault(request.Status),
            CreatedAt = now,
            UpdatedAt = now
        }).Where(decision => decision.Title.Length > 0).ToList();

        if (decisions.Count > 0)
        {
            db.Decisions.AddRange(decisions);
            await db.SaveChangesAsync(cancellationToken);
        }

        return decisions.Select(ToResponse).ToList();
    }

    public async Task<EntityResult<DecisionResponse>> UpdateAsync(
        int projectId,
        int id,
        DecisionRequest request,
        CancellationToken cancellationToken)
    {
        var decision = await db.Decisions
            .FirstOrDefaultAsync(
                decision => decision.Id == id && decision.ProjectId == projectId,
                cancellationToken);

        if (decision is null)
        {
            return await MissingAsync(projectId, cancellationToken);
        }

        decision.Title = request.Title.Trim();
        decision.Description = request.Description?.Trim() ?? string.Empty;
        decision.Status = DecisionStatus.OrDefault(request.Status);
        decision.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);

        return EntityResult<DecisionResponse>.Ok(ToResponse(decision));
    }

    public async Task<EntityStatus> DeleteAsync(int projectId, int id, CancellationToken cancellationToken)
    {
        var deleted = await db.Decisions
            .Where(decision => decision.Id == id && decision.ProjectId == projectId)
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

    private async Task<EntityResult<DecisionResponse>> MissingAsync(
        int projectId,
        CancellationToken cancellationToken) =>
        await ProjectExistsAsync(projectId, cancellationToken)
            ? EntityResult<DecisionResponse>.NotFound()
            : EntityResult<DecisionResponse>.ProjectNotFound();

    private static string TrimTitle(string title)
    {
        var trimmed = title.Trim();
        return trimmed.Length <= 200 ? trimmed : trimmed[..200].TrimEnd();
    }

    private static DecisionResponse ToResponse(Decision decision) =>
        new(
            decision.Id,
            decision.ProjectId,
            decision.Title,
            decision.Description,
            decision.Status,
            decision.CreatedAt,
            decision.UpdatedAt);
}
