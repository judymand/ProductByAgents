using System.Text;
using ProductByAgents.Api.DTOs;

namespace ProductByAgents.Api.Services;

public static class ArtifactCandidateFilter
{
    public const double NearDuplicateThreshold = 0.55;
    public const int MaxUserStories = 8;
    public const int MaxTasks = 16;
    public const int MaxTasksPerStory = 2;
    public const int MaxRisks = 6;
    public const int MaxDecisions = 8;

    public static List<T> TakeNew<T>(
        IEnumerable<T> incoming,
        IEnumerable<string> existingTitles,
        int maxTotal,
        Func<T, string> title)
    {
        var kept = Titles(existingTitles);
        var room = Math.Max(0, maxTotal - kept.Count);
        var added = new List<T>();
        foreach (var item in incoming)
        {
            if (added.Count >= room)
            {
                break;
            }

            var name = title(item)?.Trim() ?? string.Empty;
            if (name.Length == 0 || IsNearDuplicate(name, kept))
            {
                continue;
            }

            kept.Add(name);
            added.Add(item);
        }

        return added;
    }

    public static List<LinkedTask> TakeTasks(
        IEnumerable<GeneratedTask> incoming,
        IReadOnlyList<TaskResponse> existing,
        IReadOnlyList<UserStoryResponse> stories)
    {
        var room = Math.Max(0, MaxTasks - existing.Count);
        var counts = new Dictionary<int, int>();
        var titlesByStory = new Dictionary<int, List<string>>();
        var normalizedTitles = new HashSet<string>(StringComparer.Ordinal);
        foreach (var task in existing)
        {
            RememberTitle(task.Title, task.UserStoryId, titlesByStory, normalizedTitles, counts);
        }

        var added = new List<LinkedTask>();
        foreach (var task in incoming)
        {
            if (added.Count >= room)
            {
                break;
            }

            var name = task.Title?.Trim() ?? string.Empty;
            var normalized = Normalize(name);
            var storyId = MatchStory(task.UserStoryTitle, stories);
            if (name.Length == 0 || normalized.Length == 0 || storyId is null || normalizedTitles.Contains(normalized))
            {
                continue;
            }

            if (titlesByStory.TryGetValue(storyId.Value, out var storyTitles) && IsNearDuplicate(name, storyTitles))
            {
                continue;
            }

            counts.TryGetValue(storyId.Value, out var count);
            if (count >= MaxTasksPerStory)
            {
                continue;
            }

            RememberTitle(name, storyId, titlesByStory, normalizedTitles, counts);
            added.Add(new LinkedTask(task, storyId.Value));
        }

        return added;
    }

    public static bool IsNearDuplicate(string title, IReadOnlyList<string> existing)
    {
        var words = Tokens(title);
        if (words.Count == 0)
        {
            return true;
        }

        foreach (var candidate in existing)
        {
            var other = Tokens(candidate);
            if (other.Count == 0)
            {
                continue;
            }

            if (Jaccard(words, other) >= NearDuplicateThreshold)
            {
                return true;
            }
        }

        return false;
    }

    private static int? MatchStory(string? storyTitle, IReadOnlyList<UserStoryResponse> stories)
    {
        if (string.IsNullOrWhiteSpace(storyTitle))
        {
            return null;
        }

        var trimmed = storyTitle.Trim();
        foreach (var story in stories)
        {
            if (string.Equals(story.Title.Trim(), trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return story.Id;
            }
        }

        var normalized = Normalize(trimmed);
        if (normalized.Length == 0)
        {
            return null;
        }

        foreach (var story in stories)
        {
            if (Normalize(story.Title) == normalized)
            {
                return story.Id;
            }
        }

        return BestStoryMatch(trimmed, stories);
    }

    private static int? BestStoryMatch(string storyTitle, IReadOnlyList<UserStoryResponse> stories)
    {
        var words = Tokens(storyTitle);
        if (words.Count == 0)
        {
            return null;
        }

        int? bestId = null;
        var best = 0.0;
        var second = 0.0;
        foreach (var story in stories)
        {
            var score = Jaccard(words, Tokens(story.Title));
            if (score > best)
            {
                second = best;
                best = score;
                bestId = story.Id;
            }
            else if (score > second)
            {
                second = score;
            }
        }

        if (best >= 0.65 || (best >= 0.5 && best - second >= 0.15))
        {
            return bestId;
        }

        return null;
    }

    private static void RememberTitle(
        string? title,
        int? storyId,
        Dictionary<int, List<string>> titlesByStory,
        HashSet<string> normalizedTitles,
        Dictionary<int, int> counts)
    {
        var name = title?.Trim() ?? string.Empty;
        var normalized = Normalize(name);
        if (normalized.Length == 0)
        {
            return;
        }

        normalizedTitles.Add(normalized);
        if (storyId is not int id)
        {
            return;
        }

        if (!titlesByStory.TryGetValue(id, out var titles))
        {
            titles = [];
            titlesByStory[id] = titles;
        }

        titles.Add(name);
        counts[id] = counts.TryGetValue(id, out var count) ? count + 1 : 1;
    }

    private static List<string> Titles(IEnumerable<string> titles) =>
        titles
            .Where(title => !string.IsNullOrWhiteSpace(title))
            .Select(title => title.Trim())
            .ToList();

    private static string Normalize(string title) => string.Join(' ', Tokens(title));

    private static HashSet<string> Tokens(string title)
    {
        var tokens = new HashSet<string>(StringComparer.Ordinal);
        var current = new StringBuilder();
        foreach (var character in title.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(character))
            {
                current.Append(character);
                continue;
            }

            AddToken(tokens, current);
        }

        AddToken(tokens, current);
        return tokens;
    }

    private static void AddToken(HashSet<string> tokens, StringBuilder current)
    {
        if (current.Length == 0)
        {
            return;
        }

        tokens.Add(current.ToString());
        current.Clear();
    }

    private static double Jaccard(HashSet<string> left, HashSet<string> right)
    {
        var intersection = 0;
        foreach (var word in left)
        {
            if (right.Contains(word))
            {
                intersection++;
            }
        }

        var union = left.Count + right.Count - intersection;
        return union == 0 ? 0 : (double)intersection / union;
    }
}

public readonly record struct LinkedTask(GeneratedTask Task, int UserStoryId);
