using Microsoft.EntityFrameworkCore;
using ProductByAgents.Api.Data;
using ProductByAgents.Api.DTOs;
using ProductByAgents.Api.Models;

namespace ProductByAgents.Api.Services;

public class UsageCostService(AppDbContext db) : IUsageCostService
{
    public async Task<decimal> RecordAsync(
        int projectId,
        string type,
        string description,
        int inputTokens,
        int outputTokens,
        CancellationToken cancellationToken)
    {
        var known = UsageCostTypes.All.FirstOrDefault(item =>
            item.Equals(type, StringComparison.Ordinal));
        if (known is null)
        {
            throw new ArgumentException($"Usage type '{type}' is not supported.", nameof(type));
        }

        var tokensIn = Math.Max(inputTokens, 0);
        var tokensOut = Math.Max(outputTokens, 0);
        var cost = LlmPricing.Calculate(tokensIn, tokensOut);
        if (tokensIn == 0 && tokensOut == 0)
        {
            return 0m;
        }

        var text = description.Trim();
        if (text.Length > 500)
        {
            text = text[..497] + "...";
        }

        db.UsageCosts.Add(new UsageCost
        {
            ProjectId = projectId,
            Type = known,
            Description = text,
            InputTokens = tokensIn,
            OutputTokens = tokensOut,
            Cost = cost,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
        return cost;
    }

    public async Task<ProjectCostsResponse?> ListAsync(int projectId, CancellationToken cancellationToken)
    {
        var exists = await db.Projects.AnyAsync(project => project.Id == projectId, cancellationToken);
        if (!exists)
        {
            return null;
        }

        var costs = await db.UsageCosts
            .AsNoTracking()
            .Where(cost => cost.ProjectId == projectId)
            .OrderBy(cost => cost.CreatedAt)
            .ThenBy(cost => cost.Id)
            .Select(cost => new UsageCostResponse(
                cost.Id,
                cost.ProjectId,
                cost.Type,
                cost.Description,
                cost.InputTokens,
                cost.OutputTokens,
                cost.Cost,
                cost.CreatedAt))
            .ToListAsync(cancellationToken);

        var total = costs.Aggregate(0m, (sum, cost) => sum + cost.Cost);
        return new ProjectCostsResponse(costs, decimal.Round(total, 8, MidpointRounding.AwayFromZero));
    }
}
