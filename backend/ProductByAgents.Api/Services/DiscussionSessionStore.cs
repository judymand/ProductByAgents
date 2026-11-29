using ProductByAgents.Api.DTOs;

namespace ProductByAgents.Api.Services;

public interface IDiscussionSessionStore
{
    DiscussionSession? Get(int projectId);

    void Save(int projectId, DiscussionSession session);

    void Remove(int projectId);
}

public sealed class DiscussionSession
{
    public required string Question { get; init; }

    public required DocumentRequest Document { get; init; }

    public List<DiscussionTurnRecord> Turns { get; init; } = [];

    public List<string> RaisedQuestions { get; init; } = [];

    public List<DiscussResponse> VisibleMessages { get; init; } = [];

    public decimal PendingCost { get; init; }
}

public sealed class DiscussionSessionStore : IDiscussionSessionStore
{
    private readonly object _gate = new();
    private readonly Dictionary<int, DiscussionSession> _sessions = [];

    public DiscussionSession? Get(int projectId)
    {
        lock (_gate)
        {
            return _sessions.TryGetValue(projectId, out var session) ? session : null;
        }
    }

    public void Save(int projectId, DiscussionSession session)
    {
        lock (_gate)
        {
            _sessions[projectId] = session;
        }
    }

    public void Remove(int projectId)
    {
        lock (_gate)
        {
            _sessions.Remove(projectId);
        }
    }
}
