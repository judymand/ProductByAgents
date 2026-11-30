using Microsoft.EntityFrameworkCore;
using ProductByAgents.Api.Data;
using ProductByAgents.Api.DTOs;
using ProductByAgents.Api.Models;

namespace ProductByAgents.Api.Services;

public class RiskService(AppDbContext db) : IRiskService
{
    public async Task<IReadOnlyList<RiskResponse>?> ListAsync(
        int projectId,
        CancellationToken cancellationToken)
    {
        if (!await ProjectExistsAsync(projectId, cancellationToken))
        {
            return null;
        }

        var risks = await db.Risks
            .AsNoTracking()
            .Where(risk => risk.ProjectId == projectId)
            .OrderBy(risk => risk.CreatedAt)
            .ThenBy(risk => risk.Id)
            .ToListAsync(cancellationToken);

        return risks.Select(ToResponse).ToList();
    }

    public async Task<EntityResult<RiskResponse>> GetAsync(
        int projectId,
        int id,
        CancellationToken cancellationToken)
    {
        var risk = await db.Risks
            .AsNoTracking()
            .FirstOrDefaultAsync(risk => risk.Id == id && risk.ProjectId == projectId, cancellationToken);

        if (risk is not null)
        {
            return EntityResult<RiskResponse>.Ok(ToResponse(risk));
        }

        return await MissingAsync(projectId, cancellationToken);
    }

    public async Task<EntityResult<RiskResponse>> CreateAsync(
        int projectId,
        RiskRequest request,
        CancellationToken cancellationToken)
    {
        if (!await ProjectExistsAsync(projectId, cancellationToken))
        {
            return EntityResult<RiskResponse>.ProjectNotFound();
        }

        var now = DateTime.UtcNow;
        var risk = new Risk
        {
            ProjectId = projectId,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim() ?? string.Empty,
            Impact = request.Impact?.Trim() ?? string.Empty,
            Severity = RiskSeverity.OrDefault(request.Severity),
            Mitigation = request.Mitigation?.Trim() ?? string.Empty,
            Status = RiskStatus.OrDefault(request.Status),
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Risks.Add(risk);
        await db.SaveChangesAsync(cancellationToken);

        return EntityResult<RiskResponse>.Ok(ToResponse(risk));
    }

    public async Task<IReadOnlyList<RiskResponse>?> CreateManyAsync(
        int projectId,
        IReadOnlyList<RiskRequest> requests,
        CancellationToken cancellationToken)
    {
        if (!await ProjectExistsAsync(projectId, cancellationToken))
        {
            return null;
        }

        var now = DateTime.UtcNow;
        var risks = requests.Select(request => new Risk
        {
            ProjectId = projectId,
            Title = TrimTitle(request.Title),
            Description = request.Description?.Trim() ?? string.Empty,
            Impact = request.Impact?.Trim() ?? string.Empty,
            Severity = RiskSeverity.OrDefault(request.Severity),
            Mitigation = request.Mitigation?.Trim() ?? string.Empty,
            Status = RiskStatus.OrDefault(request.Status),
            CreatedAt = now,
            UpdatedAt = now
        }).Where(risk => risk.Title.Length > 0).ToList();

        if (risks.Count > 0)
        {
            db.Risks.AddRange(risks);
            await db.SaveChangesAsync(cancellationToken);
        }

        return risks.Select(ToResponse).ToList();
    }

    public async Task<EntityResult<RiskResponse>> UpdateAsync(
        int projectId,
        int id,
        RiskRequest request,
        CancellationToken cancellationToken)
    {
        var risk = await db.Risks
            .FirstOrDefaultAsync(risk => risk.Id == id && risk.ProjectId == projectId, cancellationToken);

        if (risk is null)
        {
            return await MissingAsync(projectId, cancellationToken);
        }

        risk.Title = request.Title.Trim();
        risk.Description = request.Description?.Trim() ?? string.Empty;
        risk.Impact = request.Impact?.Trim() ?? string.Empty;
        risk.Severity = RiskSeverity.OrDefault(request.Severity);
        risk.Mitigation = request.Mitigation?.Trim() ?? string.Empty;
        risk.Status = RiskStatus.OrDefault(request.Status);
        risk.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);

        return EntityResult<RiskResponse>.Ok(ToResponse(risk));
    }

    public async Task<EntityStatus> DeleteAsync(int projectId, int id, CancellationToken cancellationToken)
    {
        var deleted = await db.Risks
            .Where(risk => risk.Id == id && risk.ProjectId == projectId)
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

    private async Task<EntityResult<RiskResponse>> MissingAsync(int projectId, CancellationToken cancellationToken) =>
        await ProjectExistsAsync(projectId, cancellationToken)
            ? EntityResult<RiskResponse>.NotFound()
            : EntityResult<RiskResponse>.ProjectNotFound();

    private static string TrimTitle(string title)
    {
        var trimmed = title.Trim();
        return trimmed.Length <= 200 ? trimmed : trimmed[..200].TrimEnd();
    }

    private static RiskResponse ToResponse(Risk risk) =>
        new(
            risk.Id,
            risk.ProjectId,
            risk.Title,
            risk.Description,
            risk.Impact,
            risk.Severity,
            risk.Mitigation,
            risk.Status,
            risk.CreatedAt,
            risk.UpdatedAt);
}
