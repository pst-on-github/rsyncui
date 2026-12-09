namespace RsyncUi.Models;

/// <summary>Finds search matches and error lines in the log text.</summary>
public static class LogSearch
{
    /// <summary>The prefix the app puts in front of everything rsync writes to stderr.</summary>
    public const string ErrorPrefix = "! ";

    /// <summary>Start positions of all (case-insensitive) occurrences of <paramref name="query"/>.</summary>
    public static List<int> FindAll(string text, string query)
    {
        var result = new List<int>();
        if (query.Length == 0) return result;
        for (var i = text.IndexOf(query, StringComparison.OrdinalIgnoreCase); i >= 0;
             i = text.IndexOf(query, i + query.Length, StringComparison.OrdinalIgnoreCase))
            result.Add(i);
        return result;
    }

    /// <summary>Start positions of all lines that begin with <see cref="ErrorPrefix"/>.</summary>
    public static List<int> FindErrorLines(string text)
    {
        var result = new List<int>();
        if (text.StartsWith(ErrorPrefix, StringComparison.Ordinal)) result.Add(0);
        for (var i = text.IndexOf("\n" + ErrorPrefix, StringComparison.Ordinal); i >= 0;
             i = text.IndexOf("\n" + ErrorPrefix, i + 1, StringComparison.Ordinal))
            result.Add(i + 1);
        return result;
    }

    /// <summary>Length of the line starting at <paramref name="start"/>, without the line break.</summary>
    public static int LineLength(string text, int start)
    {
        var end = text.IndexOfAny(['\r', '\n'], start);
        return (end < 0 ? text.Length : end) - start;
    }

    /// <summary>Zero-based line number of a character position.</summary>
    public static int LineIndexOf(string text, int position) =>
        text.AsSpan(0, Math.Min(position, text.Length)).Count('\n');

    /// <summary>Index into <paramref name="positions"/> of the first one after <paramref name="current"/>, wrapping to the first; -1 if none.</summary>
    public static int Next(List<int> positions, int current)
    {
        if (positions.Count == 0) return -1;
        var i = positions.FindIndex(p => p > current);
        return i >= 0 ? i : 0;
    }

    /// <summary>Index into <paramref name="positions"/> of the last one before <paramref name="current"/>, wrapping to the last; -1 if none.</summary>
    public static int Previous(List<int> positions, int current)
    {
        if (positions.Count == 0) return -1;
        var i = positions.FindLastIndex(p => p < current);
        return i >= 0 ? i : positions.Count - 1;
    }
}
