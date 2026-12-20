using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.YtDlpDownloader.Services;

/// <summary>Prüft Abos (Kanäle, Playlists) auf neue Videos und reiht sie in die Warteschlange ein.</summary>
public class SubscriptionService
{
    private const int MaxSeen = 5000;

    private static readonly Regex YouTubeChannelRoot = new(
        @"^https?://(www\.|m\.)?youtube\.com/(@[^/?#]+|channel/[^/?#]+|c/[^/?#]+|user/[^/?#]+)/?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly SubscriptionStore _store;
    private readonly HistoryStore _history;

    public SubscriptionService(DownloadService downloads, SubscriptionStore store, HistoryStore history)
    {
        _store = store;
        _history = history;
        SearchFunc = downloads.SearchAsync;
        EnqueueFunc = (url, mode, title, target, type, sub) => downloads.Enqueue(url, mode, title, target, type, sub);
    }

    /// <summary>Austauschbar für Tests.</summary>
    public Func<string, int, CancellationToken, Task<IReadOnlyList<SearchItem>>> SearchFunc { get; set; }

    /// <summary>Austauschbar für Tests.</summary>
    public Action<string, string, string?, string?, string?, string?> EnqueueFunc { get; set; }

    public bool Checking { get; private set; }

    /// <summary>YouTube-Kanal-Startseiten zeigen nur Tabs; mit "/videos" erhält man die Videoliste.</summary>
    public static string NormalizeUrl(string url)
    {
        var u = url.Trim();
        return YouTubeChannelRoot.IsMatch(u) ? u.TrimEnd('/') + "/videos" : u;
    }

    public static string DefaultName(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u)) return url;
        var last = u.AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries)
            .LastOrDefault(s => !s.Equals("videos", StringComparison.OrdinalIgnoreCase));
        return string.IsNullOrEmpty(last) ? u.Host : last;
    }

    /// <summary>Startet die Prüfung im Hintergrund; false, wenn bereits eine läuft.</summary>
    public bool StartCheck(Guid? only)
    {
        if (Checking) return false;
        _ = Task.Run(() => CheckAsync(only, CancellationToken.None));
        return true;
    }

    /// <summary>Prüft alle aktiven Abos (oder nur das angegebene, auch wenn es deaktiviert ist).</summary>
    public async Task<bool> CheckAsync(Guid? only, CancellationToken ct)
    {
        if (!await _gate.WaitAsync(0, ct).ConfigureAwait(false)) return false;
        Checking = true;
        try
        {
            var subs = _store.All().Where(s => only == null ? s.Enabled : s.Id == only).ToList();
            foreach (var sub in subs)
            {
                ct.ThrowIfCancellationRequested();
                await CheckOneAsync(sub, ct).ConfigureAwait(false);
            }
        }
        finally
        {
            Checking = false;
            _gate.Release();
        }

        return true;
    }

    internal async Task CheckOneAsync(Subscription sub, CancellationToken ct)
    {
        try
        {
            var items = await SearchFunc(sub.Url, 100, ct).ConfigureAwait(false);
            var seen = sub.Seen.ToHashSet();
            var done = _history.DoneKeys();

            void Mark(string key)
            {
                if (seen.Add(key)) sub.Seen.Add(key);
            }

            var fresh = items.Where(i => !seen.Contains(HistoryStore.Key(i.Url))).ToList();
            if (sub.LastCheck == null)
            {
                // Erste Prüfung: bestehende Videos nur merken, außer den N neuesten.
                var initial = Math.Max(0, sub.InitialCount);
                foreach (var old in fresh.Skip(initial)) Mark(HistoryStore.Key(old.Url));
                fresh = fresh.Take(initial).ToList();
            }

            var queued = 0;
            var skipped = 0;
            var rest = 0;
            var cap = Math.Max(1, sub.MaxPerRun);
            foreach (var item in fresh)
            {
                var key = HistoryStore.Key(item.Url);
                if (done.Contains(key) || !Matches(sub, item))
                {
                    Mark(key);
                    skipped++;
                    continue;
                }

                if (queued >= cap)
                {
                    rest++;
                    continue;
                }

                EnqueueFunc(item.Url, sub.Mode, item.Title, sub.TargetPath, sub.MediaType, sub.SubFolder);
                Mark(key);
                queued++;
            }

            if (sub.Seen.Count > MaxSeen) sub.Seen = sub.Seen.TakeLast(MaxSeen).ToList();

            sub.LastCheck = DateTime.UtcNow;
            sub.LastResult = $"{queued} neu eingereiht, {skipped} übersprungen" + (rest > 0 ? $", {rest} folgen beim nächsten Lauf" : string.Empty);
            PluginLog.Info($"Abo '{sub.Name}': {sub.LastResult}");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            sub.LastResult = "Fehler: " + ex.Message;
            PluginLog.Error($"Abo '{sub.Name}': {ex.Message}");
        }
        finally
        {
            _store.Save();
        }
    }

    internal static bool Matches(Subscription sub, SearchItem item)
    {
        var title = item.Title ?? string.Empty;

        var include = Split(sub.TitleContains);
        if (include.Count > 0 && !include.Any(w => title.Contains(w, StringComparison.OrdinalIgnoreCase))) return false;

        var exclude = Split(sub.TitleExcludes);
        if (exclude.Any(w => title.Contains(w, StringComparison.OrdinalIgnoreCase))) return false;

        if (sub.MinDurationMinutes > 0 && item.Duration is double d && d < sub.MinDurationMinutes * 60.0) return false;

        return true;
    }

    private static List<string> Split(string? text) =>
        (text ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
}
