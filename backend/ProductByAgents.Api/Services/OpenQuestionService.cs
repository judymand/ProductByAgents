using Microsoft.EntityFrameworkCore;
using ProductByAgents.Api.Data;
using ProductByAgents.Api.DTOs;
using ProductByAgents.Api.Models;

namespace ProductByAgents.Api.Services;

public class OpenQuestionService(AppDbContext db) : IOpenQuestionService
{
    public async Task<IReadOnlyList<OpenQuestionResponse>?> ListAsync(
        int projectId,
        CancellationToken cancellationToken)
    {
        var projectExists = await db.Projects
            .AsNoTracking()
            .AnyAsync(project => project.Id == projectId, cancellationToken);

        if (!projectExists)
        {
            return null;
        }

        var questions = await db.OpenQuestions
            .AsNoTracking()
            .Where(question => question.ProjectId == projectId)
            .OrderBy(question => question.Id)
            .ToListAsync(cancellationToken);

        return questions.Select(ToResponse).ToList();
    }

    public async Task<IReadOnlyList<OpenQuestionResponse>> SyncAsync(
        int projectId,
        IReadOnlyList<OpenQuestionDraft> questions,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var existing = await db.OpenQuestions
            .Where(question => question.ProjectId == projectId)
            .ToListAsync(cancellationToken);

        var kept = new HashSet<OpenQuestion>();
        foreach (var draft in Distinct(questions))
        {
            var row = existing.FirstOrDefault(question =>
                !kept.Contains(question) && OpenQuestionText.Same(question.Question, draft.Question));

            if (row is null)
            {
                row = new OpenQuestion
                {
                    ProjectId = projectId,
                    Question = draft.Question,
                    Status = draft.Status,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                db.OpenQuestions.Add(row);
                existing.Add(row);
            }
            else if (!string.Equals(row.Status, draft.Status, StringComparison.Ordinal))
            {
                row.Status = draft.Status;
                row.UpdatedAt = now;
            }

            kept.Add(row);
        }

        foreach (var row in existing)
        {
            if (kept.Contains(row) || row.Status == OpenQuestionStatus.Resolved)
            {
                continue;
            }

            row.Status = OpenQuestionStatus.Resolved;
            row.UpdatedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);

        return existing
            .OrderBy(question => question.Id)
            .Select(ToResponse)
            .ToList();
    }

    public async Task SetStatusAsync(
        int projectId,
        string question,
        string status,
        CancellationToken cancellationToken)
    {
        var canonical = OpenQuestionStatus.Normalize(status);
        var rows = await db.OpenQuestions
            .Where(item => item.ProjectId == projectId)
            .ToListAsync(cancellationToken);

        var match = rows.FirstOrDefault(item =>
            item.Status != OpenQuestionStatus.Resolved && OpenQuestionText.Same(item.Question, question));
        if (match is null || match.Status == canonical)
        {
            return;
        }

        match.Status = canonical;
        match.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    private static List<OpenQuestionDraft> Distinct(IReadOnlyList<OpenQuestionDraft> questions)
    {
        var unique = new List<OpenQuestionDraft>();
        foreach (var question in questions)
        {
            var text = question.Question.Trim();
            if (text.Length == 0 || unique.Any(item => OpenQuestionText.Same(item.Question, text)))
            {
                continue;
            }

            unique.Add(new OpenQuestionDraft(text, OpenQuestionStatus.Normalize(question.Status)));
        }

        return unique;
    }

    private static OpenQuestionResponse ToResponse(OpenQuestion question) =>
        new(
            question.Id,
            question.ProjectId,
            question.Question,
            question.Status,
            question.CreatedAt,
            question.UpdatedAt);
}
