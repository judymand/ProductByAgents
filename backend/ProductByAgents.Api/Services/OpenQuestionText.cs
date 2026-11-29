using System.Text.RegularExpressions;

namespace ProductByAgents.Api.Services;

public static class OpenQuestionText
{
    private static readonly Regex Bullet = new(@"^(?:[-*+]|\d+[.)])\s+", RegexOptions.Compiled);
    private static readonly Regex Status = new(@"\[(?:resolved|unresolved|blocked|discussed)\]\s*", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static bool Same(string left, string right)
    {
        var a = Normalize(left);
        var b = Normalize(right);
        if (a.Length == 0 || b.Length == 0)
        {
            return false;
        }

        if (a == b)
        {
            return true;
        }

        return a.Length >= 12 && b.Length >= 12 && (a.Contains(b, StringComparison.Ordinal) || b.Contains(a, StringComparison.Ordinal));
    }

    private static string Normalize(string value)
    {
        var line = Bullet.Replace(value.Trim(), string.Empty);
        line = Status.Replace(line, string.Empty);
        line = Regex.Replace(line, @"\s+", " ").Trim();
        return line.Trim('.', '?', '!', ':', ';', '"', '\'', '`', '*', '_', '~').ToLowerInvariant();
    }
}
