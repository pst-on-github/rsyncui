using System.Text.Json;

namespace RsyncUi.Models;

/// <summary>Settings kept between runs, stored as JSON in the user's Application Support folder.</summary>
public sealed class AppSettings
{
    public const int MaxHistory = 3;

    public List<string> SourceHistory { get; set; } = [];
    public List<string> DestinationHistory { get; set; } = [];
    public List<string> FilterHistory { get; set; } = [];

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RsyncUi", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), JsonOptions) ?? new();
        }
        catch { /* unreadable or old format: start fresh */ }
        return new();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch { /* not worth interrupting a sync for */ }
    }

    /// <summary>Returns a new list with <paramref name="value"/> first, duplicates removed, at most <see cref="MaxHistory"/> entries.</summary>
    public static List<string> Push(IEnumerable<string> history, string value)
    {
        value = value.Trim();
        if (value.Length == 0) return history.ToList();
        return history.Where(h => h != value).Prepend(value).Take(MaxHistory).ToList();
    }
}
