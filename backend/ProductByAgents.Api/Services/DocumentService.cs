using Microsoft.EntityFrameworkCore;
using ProductByAgents.Api.Data;
using ProductByAgents.Api.DTOs;
using ProductByAgents.Api.Models;

namespace ProductByAgents.Api.Services;

public class DocumentService(AppDbContext db) : IDocumentService
{
    public async Task<DocumentResponse?> GetByProjectIdAsync(int projectId, CancellationToken cancellationToken)
    {
        var document = await db.Documents
            .AsNoTracking()
            .FirstOrDefaultAsync(document => document.ProjectId == projectId, cancellationToken);

        return document is null ? null : ToResponse(document);
    }

    public async Task<DocumentLatestChangesResponse?> GetLatestChangesAsync(
        int projectId,
        CancellationToken cancellationToken)
    {
        var documentId = await db.Documents
            .AsNoTracking()
            .Where(document => document.ProjectId == projectId)
            .Select(document => (int?)document.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (documentId is null)
        {
            return null;
        }

        var latestAt = await db.DocumentChanges
            .Where(change => change.DocumentId == documentId)
            .MaxAsync(change => (DateTime?)change.ChangedAt, cancellationToken);

        if (latestAt is null)
        {
            return new DocumentLatestChangesResponse(documentId.Value, null, null, []);
        }

        var changes = await db.DocumentChanges
            .AsNoTracking()
            .Where(change => change.DocumentId == documentId && change.ChangedAt == latestAt)
            .OrderBy(change => change.Id)
            .ToListAsync(cancellationToken);

        var sections = changes
            .GroupBy(change => change.Section)
            .Select(group => group.Last())
            .Select(change => new DocumentSectionChangeResponse(change.Section, change.OldValue, change.NewValue))
            .ToList();

        var changedBy = changes.LastOrDefault()?.ChangedBy;
        return new DocumentLatestChangesResponse(documentId.Value, latestAt, changedBy, sections);
    }

    public async Task<DocumentResponse?> UpsertAsync(
        int projectId,
        DocumentRequest request,
        CancellationToken cancellationToken)
    {
        var projectExists = await db.Projects
            .AnyAsync(project => project.Id == projectId, cancellationToken);

        if (!projectExists)
        {
            return null;
        }

        var now = DateTime.UtcNow;
        var document = await db.Documents
            .FirstOrDefaultAsync(document => document.ProjectId == projectId, cancellationToken);

        if (document is null)
        {
            document = new Document
            {
                ProjectId = projectId,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Documents.Add(document);
        }

        ApplySections(document, request, now);
        await db.SaveChangesAsync(cancellationToken);

        return ToResponse(document);
    }

    public async Task<DocumentResponse?> UpdateSectionAsync(
        int projectId,
        string section,
        string? value,
        string? changedBy,
        CancellationToken cancellationToken)
    {
        if (!DocumentSections.All.Contains(section))
        {
            throw new ArgumentException($"Unknown document section '{section}'.", nameof(section));
        }

        var projectExists = await db.Projects
            .AnyAsync(project => project.Id == projectId, cancellationToken);

        if (!projectExists)
        {
            return null;
        }

        var now = DateTime.UtcNow;
        var document = await db.Documents
            .FirstOrDefaultAsync(document => document.ProjectId == projectId, cancellationToken);

        if (document is null)
        {
            document = new Document
            {
                ProjectId = projectId,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Documents.Add(document);
        }

        var actor = string.IsNullOrWhiteSpace(changedBy) ? "User" : changedBy.Trim();
        var changed = section switch
        {
            DocumentSections.Overview => SetSection(document, section, document.Overview, value, updated => document.Overview = updated, now, actor),
            DocumentSections.ProblemStatement => SetSection(document, section, document.ProblemStatement, value, updated => document.ProblemStatement = updated, now, actor),
            DocumentSections.TargetUsers => SetSection(document, section, document.TargetUsers, value, updated => document.TargetUsers = updated, now, actor),
            DocumentSections.InitialScope => SetSection(document, section, document.InitialScope, value, updated => document.InitialScope = updated, now, actor),
            DocumentSections.UserFlow => SetSection(document, section, document.UserFlow, value, updated => document.UserFlow = updated, now, actor),
            DocumentSections.Architecture => SetSection(document, section, document.Architecture, value, updated => document.Architecture = updated, now, actor),
            DocumentSections.EdgeCases => SetSection(document, section, document.EdgeCases, value, updated => document.EdgeCases = updated, now, actor),
            DocumentSections.NonFunctional => SetSection(document, section, document.NonFunctional, value, updated => document.NonFunctional = updated, now, actor),
            _ => false
        };

        if (changed)
        {
            document.UpdatedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(document);
    }

    private void ApplySections(Document document, DocumentRequest request, DateTime now)
    {
        var changedBy = string.IsNullOrWhiteSpace(request.ChangedBy) ? "User" : request.ChangedBy.Trim();
        var changed = false;

        changed |= SetSection(document, DocumentSections.Overview, document.Overview, request.Overview, value => document.Overview = value, now, changedBy);
        changed |= SetSection(document, DocumentSections.ProblemStatement, document.ProblemStatement, request.ProblemStatement, value => document.ProblemStatement = value, now, changedBy);
        changed |= SetSection(document, DocumentSections.TargetUsers, document.TargetUsers, request.TargetUsers, value => document.TargetUsers = value, now, changedBy);
        changed |= SetSection(document, DocumentSections.InitialScope, document.InitialScope, request.InitialScope, value => document.InitialScope = value, now, changedBy);
        changed |= SetSection(document, DocumentSections.UserFlow, document.UserFlow, request.UserFlow, value => document.UserFlow = value, now, changedBy);
        changed |= SetSection(document, DocumentSections.Architecture, document.Architecture, request.Architecture, value => document.Architecture = value, now, changedBy);
        changed |= SetSection(document, DocumentSections.EdgeCases, document.EdgeCases, request.EdgeCases, value => document.EdgeCases = value, now, changedBy);
        changed |= SetSection(document, DocumentSections.NonFunctional, document.NonFunctional, request.NonFunctional, value => document.NonFunctional = value, now, changedBy);

        if (changed)
        {
            document.UpdatedAt = now;
        }
    }

    private bool SetSection(
        Document document,
        string section,
        string? current,
        string? incoming,
        Action<string?> assign,
        DateTime now,
        string changedBy)
    {
        if (string.Equals(current, incoming, StringComparison.Ordinal))
        {
            return false;
        }

        assign(incoming);
        db.DocumentChanges.Add(new DocumentChange
        {
            Document = document,
            Section = section,
            OldValue = current,
            NewValue = incoming,
            ChangedAt = now,
            ChangedBy = changedBy
        });

        return true;
    }

    private static DocumentResponse ToResponse(Document document) =>
        new(
            document.Id,
            document.ProjectId,
            document.Overview,
            document.ProblemStatement,
            document.TargetUsers,
            document.InitialScope,
            document.UserFlow,
            document.Architecture,
            document.EdgeCases,
            document.NonFunctional,
            document.CreatedAt,
            document.UpdatedAt);
}
