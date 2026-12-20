using System.Text.Json;
using System.Text.RegularExpressions;
using MediaBrowser.Common.Configuration;

namespace Jellyfin.Plugin.YtDlpDownloader.Services;

public record HistoryEntry(Guid Id, string Title, string Url, string Mode, string? MediaType, string Folder, string State, string? Error, DateTime Finished);

/// <summary>Speichert die letzten Downloads als JSON-Datei im Jellyfin-Datenordner.</summary>
public class HistoryStore
{
    private const int MaxEntries = 500;
    private static readonly Regex YouTubeId = new(@"(?:[?&]v=|youtu\.be/|/shorts/|/embed/)([A-Za-z0-9_-]{11})", RegexOptions.Compiled);

    private readonly object _gate = new();
    private readonly string _file;
    private List<HistoryEntry> _items;

    public HistoryStore(IApplicationPaths paths)
    {
        var dir = Path.Combine(paths.DataPath, "ytdlp-tools");
        Directory.CreateDirectory(dir);
        _file = Path.Combine(dir, "history.json");
        _items = Load();
    }

    /// <summary>Vergleichsschlüssel einer URL (YouTube-Video-ID oder kleingeschriebene URL).</summary>
    public static string Key(string url)
    {
        var m = YouTubeId.Match(url);
        return m.Success ? "yt:" + m.Groups[1].Value : url.Trim().ToLowerInvariant();
    }

    public IReadOnlyList<HistoryEntry> List()
    {
        lock (_gate)
        {
            return _items.OrderByDescending(i => i.Finished).ToList();
        }
    }

    public HashSet<string> DoneKeys()
    {
        lock (_gate)
        {
            return _items.Where(i => i.State == "Done").Select(i => Key(i.Url)).ToHashSet();
        }
    }

    public void Add(HistoryEntry entry)
    {
        lock (_gate)
        {
            _items.Add(entry);
            if (_items.Count > MaxEntries)
            {
                _items = _items.OrderByDescending(i => i.Finished).Take(MaxEntries).ToList();
            }

            Save();
        }
    }

    public bool Remove(Guid id)
    {
        lock (_gate)
        {
            var removed = _items.RemoveAll(i => i.Id == id) > 0;
            if (removed) Save();
            return removed;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _items.Clear();
            Save();
        }
    }

    private List<HistoryEntry> Load()
    {
        try
        {
            if (File.Exists(_file))
            {
                return JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(_file)) ?? new List<HistoryEntry>();
            }
        }
        catch (Exception ex)
        {
            PluginLog.Warn("Verlauf konnte nicht gelesen werden: " + ex.Message);
        }

        return new List<HistoryEntry>();
    }

    private void Save()
    {
        try
        {
            File.WriteAllText(_file, JsonSerializer.Serialize(_items));
        }
        catch (Exception ex)
        {
            PluginLog.Warn("Verlauf konnte nicht gespeichert werden: " + ex.Message);
        }
    }
}
