using Microsoft.EntityFrameworkCore;
using ProductByAgents.Api.Data;
using ProductByAgents.Api.DTOs;
using ProductByAgents.Api.Models;

namespace ProductByAgents.Api.Services;

public interface IAgentConversationService
{
    Task AppendOpeningAsync(
        int projectId,
        string key,
        string topic,
        string author,
        string role,
        string body,
        CancellationToken cancellationToken);

    Task AppendAsync(
        int projectId,
        string key,
        string topic,
        string author,
        string role,
        string body,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AgentConversationResponse>> ListAsync(int projectId, CancellationToken cancellationToken);
}

public static class AgentConversationTopics
{
    public const string BuildKey = "build";

    public const string BuildTopic = "Project creation";

    public static string QuestionKey(string question) => "question:" + question.Trim();
}

public class AgentConversationService(AppDbContext db) : IAgentConversationService
{
    public async Task AppendOpeningAsync(
        int projectId,
        string key,
        string topic,
        string author,
        string role,
        string body,
        CancellationToken cancellationToken)
    {
        var exists = await db.AgentConversations
            .AnyAsync(item => item.ProjectId == projectId && item.Key == key, cancellationToken);
        if (exists)
        {
            return;
        }

        await AppendAsync(projectId, key, topic, author, role, body, cancellationToken);
    }

    public async Task AppendAsync(
        int projectId,
        string key,
        string topic,
        string author,
        string role,
        string body,
        CancellationToken cancellationToken)
    {
        var text = body.Trim();
        if (text.Length == 0)
        {
            return;
        }

        var now = DateTime.UtcNow;
        var conversation = await db.AgentConversations
            .FirstOrDefaultAsync(item => item.ProjectId == projectId && item.Key == key, cancellationToken);
        if (conversation is null)
        {
            conversation = new AgentConversation
            {
                ProjectId = projectId,
                Key = key,
                Topic = topic.Trim(),
                CreatedAt = now,
                UpdatedAt = now
            };
            db.AgentConversations.Add(conversation);
        }
        else
        {
            conversation.UpdatedAt = now;
        }

        db.AgentConversationMessages.Add(new AgentConversationMessage
        {
            Conversation = conversation,
            Author = author.Trim(),
            Role = role.Trim(),
            Body = text,
            CreatedAt = now
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AgentConversationResponse>> ListAsync(
        int projectId,
        CancellationToken cancellationToken)
    {
        var conversations = await db.AgentConversations
            .AsNoTracking()
            .Include(conversation => conversation.Messages)
            .Where(conversation => conversation.ProjectId == projectId)
            .OrderBy(conversation => conversation.CreatedAt)
            .ToListAsync(cancellationToken);

        return conversations
            .Select(conversation => new AgentConversationResponse(
                conversation.Id,
                conversation.Key,
                conversation.Topic,
                conversation.CreatedAt,
                conversation.UpdatedAt,
                conversation.Messages
                    .OrderBy(message => message.Id)
                    .Select(message => new AgentConversationMessageResponse(
                        message.Id,
                        message.Author,
                        message.Role,
                        message.Body,
                        message.CreatedAt))
                    .ToList()))
            .ToList();
    }
}
