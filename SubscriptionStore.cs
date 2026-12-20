using System.Text.Json;
using MediaBrowser.Common.Configuration;

namespace Jellyfin.Plugin.YtDlpDownloader.Services;

public class Subscription
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Mode { get; set; } = "video";
    public string? MediaType { get; set; }
    public string? SubFolder { get; set; }
    public string? TargetPath { get; set; }
    public bool Enabled { get; set; } = true;

    /// <summary>Beim ersten Prüfen so viele der neuesten Videos laden (0 = nur ab jetzt).</summary>
    public int InitialCount { get; set; }

    /// <summary>Höchstens so viele neue Videos pro Prüfung einreihen.</summary>
    public int MaxPerRun { get; set; } = 5;

    public int MinDurationMinutes { get; set; }
    public string? TitleContains { get; set; }
    public string? TitleExcludes { get; set; }
    public DateTime? LastCheck { get; set; }
    public string? LastResult { get; set; }

    /// <summary>Bereits bekannte Videos (Schlüssel aus HistoryStore.Key).</summary>
    public List<string> Seen { get; set; } = new();
}

/// <summary>Speichert die Abos als JSON-Datei im Jellyfin-Datenordner.</summary>
public class SubscriptionStore
{
    private readonly object _gate = new();
    private readonly string _file;
    private readonly List<Subscription> _items;

    public SubscriptionStore(IApplicationPaths paths)
    {
        var dir = Path.Combine(paths.DataPath, "ytdlp-tools");
        Directory.CreateDirectory(dir);
        _file = Path.Combine(dir, "subscriptions.json");
        _items = Load();
    }

    public IReadOnlyList<Subscription> All()
    {
        lock (_gate)
        {
            return _items.ToList();
        }
    }

    public Subscription? Get(Guid id)
    {
        lock (_gate)
        {
            return _items.FirstOrDefault(s => s.Id == id);
        }
    }

    public void Upsert(Subscription sub)
    {
        lock (_gate)
        {
            if (!_items.Contains(sub)) _items.Add(sub);
            SaveLocked();
        }
    }

    public bool Remove(Guid id)
    {
        lock (_gate)
        {
            var removed = _items.RemoveAll(s => s.Id == id) > 0;
            if (removed) SaveLocked();
            return removed;
        }
    }

    public void Save()
    {
        lock (_gate)
        {
            SaveLocked();
        }
    }

    private List<Subscription> Load()
    {
        try
        {
            if (File.Exists(_file))
            {
                return JsonSerializer.Deserialize<List<Subscription>>(File.ReadAllText(_file)) ?? new List<Subscription>();
            }
        }
        catch (Exception ex)
        {
            PluginLog.Warn("Abos konnten nicht gelesen werden: " + ex.Message);
        }

        return new List<Subscription>();
    }

    private void SaveLocked()
    {
        try
        {
            File.WriteAllText(_file, JsonSerializer.Serialize(_items));
        }
        catch (Exception ex)
        {
            PluginLog.Warn("Abos konnten nicht gespeichert werden: " + ex.Message);
        }
    }
}
