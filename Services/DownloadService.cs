using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Channels;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.YtDlpDownloader.Services;

public enum JobState { Queued, Running, Done, Failed, Cancelled }

public class DownloadJob
{
    public Guid Id { get; } = Guid.NewGuid();
    public string Url { get; init; } = string.Empty;
    public string? Title { get; set; }
    public string Mode { get; init; } = "video"; // video | audio
    public string? TargetPath { get; init; }
    public string? MediaType { get; init; }
    public string? SubFolder { get; init; }
    public JobState State { get; set; } = JobState.Queued;
    public double Progress { get; set; }
    public string? Speed { get; set; }
    public string? Eta { get; set; }
    public string? Error { get; set; }
    public string? OutputDir { get; set; }
    public DateTime Created { get; } = DateTime.UtcNow;
    internal CancellationTokenSource Cts { get; } = new();
}

public record SearchItem(string Id, string Title, string? Channel, double? Duration, string? Thumbnail, string Url, string? Site);

public class DownloadService : BackgroundService
{
    private static readonly Regex Percent = new(@"([0-9]+(?:\.[0-9]+)?)\s*%", RegexOptions.Compiled);
    private static readonly Regex SafeLangs = new(@"^[A-Za-z0-9,.*_-]+$", RegexOptions.Compiled);

    private readonly Channel<DownloadJob> _queue = Channel.CreateUnbounded<DownloadJob>();
    private readonly ConcurrentDictionary<Guid, DownloadJob> _jobs = new();
    private readonly ILibraryManager _libraryManager;
    private readonly ToolManager _tools;
    private readonly HistoryStore _history;
    private readonly ILogger<DownloadService> _logger;
    private int _running;

    public DownloadService(ILibraryManager libraryManager, ToolManager tools, HistoryStore history, ILogger<DownloadService> logger)
    {
        _libraryManager = libraryManager;
        _tools = tools;
        _history = history;
        _logger = logger;
    }

    public IReadOnlyList<DownloadJob> Jobs => _jobs.Values.OrderByDescending(j => j.Created).Take(50).ToList();

    public static bool IsValidUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps);

    public DownloadJob Enqueue(string url, string mode, string? title, string? targetPath, string? mediaType, string? subFolder)
    {
        // Beendete Aufträge nach einem Tag aus dem Speicher entfernen (der Verlauf bleibt erhalten).
        foreach (var old in _jobs.Values.Where(j => j.State is JobState.Done or JobState.Failed or JobState.Cancelled && j.Created < DateTime.UtcNow.AddDays(-1)).ToList())
        {
            _jobs.TryRemove(old.Id, out _);
        }

        var job = new DownloadJob
        {
            Url = url,
            Mode = mode == "audio" ? "audio" : "video",
            Title = title,
            TargetPath = targetPath,
            MediaType = mediaType,
            SubFolder = subFolder
        };
        _jobs[job.Id] = job;
        _queue.Writer.TryWrite(job);
        PluginLog.Info($"In Warteschlange: {title ?? url}");
        return job;
    }

    public bool Cancel(Guid id)
    {
        if (!_jobs.TryGetValue(id, out var job)) return false;
        job.Cts.Cancel();
        if (job.State == JobState.Queued) job.State = JobState.Cancelled;
        return true;
    }

    public static (bool Ok, string Message) CheckPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return (false, "Kein Pfad angegeben.");
        if (!Path.IsPathRooted(path)) return (false, "Der Pfad muss absolut sein (z. B. /media/youtube).");
        try
        {
            var full = Path.GetFullPath(path.Trim());
            EnsureWritable(full);
            return (true, $"Schreibzugriff auf '{full}' ist möglich (Benutzer: {Environment.UserName}).");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public async Task<IReadOnlyList<SearchItem>> SearchAsync(string query, int limit, CancellationToken ct)
    {
        var psi = NewStartInfo(_tools.ResolveYtDlp());
        var a = psi.ArgumentList;
        AddJsRuntime(a);
        a.Add("--flat-playlist");
        a.Add("-j");
        a.Add("--no-warnings");

        string target;
        if (IsValidUrl(query))
        {
            a.Add("--playlist-items");
            a.Add("1:100");
            target = query;
        }
        else
        {
            target = string.Create(CultureInfo.InvariantCulture, $"ytsearch{Math.Clamp(limit, 1, 30)}:{query}");
        }

        a.Add("--");
        a.Add(target);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(90));

        using var p = Process.Start(psi) ?? throw new InvalidOperationException("yt-dlp konnte nicht gestartet werden.");
        using var reg = cts.Token.Register(() => { try { p.Kill(true); } catch { /* bereits beendet */ } });

        var errTask = p.StandardError.ReadToEndAsync();
        var items = new List<SearchItem>();
        string? line;
        while ((line = await p.StandardOutput.ReadLineAsync().ConfigureAwait(false)) != null)
        {
            var item = ParseSearchLine(line);
            if (item != null) items.Add(item);
        }

        await p.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
        var err = (await errTask.ConfigureAwait(false)).Trim();
        cts.Token.ThrowIfCancellationRequested();

        if (items.Count == 0 && p.ExitCode != 0)
        {
            PluginLog.Error("Suche fehlgeschlagen: " + err);
            throw new InvalidOperationException(string.IsNullOrEmpty(err) ? "Suche fehlgeschlagen." : err);
        }

        return items;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        PluginLog.Info("yt-dlp Downloader gestartet.");
        await foreach (var job in _queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            if (job.State == JobState.Cancelled) continue;

            while (Volatile.Read(ref _running) >= Math.Clamp(Plugin.Instance!.Configuration.MaxParallel, 1, 5))
            {
                await Task.Delay(500, stoppingToken).ConfigureAwait(false);
            }

            Interlocked.Increment(ref _running);
            _ = Task.Run(
                async () =>
                {
                    try { await RunJobAsync(job, stoppingToken).ConfigureAwait(false); }
                    finally { Interlocked.Decrement(ref _running); }
                },
                stoppingToken);
        }
    }

    private async Task RunJobAsync(DownloadJob job, CancellationToken stoppingToken)
    {
        var cfg = Plugin.Instance!.Configuration;
        var title = job.Title ?? job.Url;
        job.State = JobState.Running;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, job.Cts.Token);
        PluginLog.Info($"Start: {title}");

        try
        {
            var outDir = ResolveOutput(cfg, job, out var template);
            job.OutputDir = outDir;
            EnsureWritable(outDir);

            var psi = NewStartInfo(_tools.ResolveYtDlp());
            var a = psi.ArgumentList;
            AddJsRuntime(a);
            a.Add("--newline");
            a.Add("--progress-template");
            a.Add("download:PROG %(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s");
            if (!cfg.AllowPlaylists) a.Add("--no-playlist");

            var ffmpeg = _tools.ResolveFfmpeg();
            if (!string.IsNullOrWhiteSpace(ffmpeg)) { a.Add("--ffmpeg-location"); a.Add(ffmpeg); }

            if (cfg.LimitRateMBps > 0)
            {
                a.Add("--limit-rate");
                a.Add(string.Create(CultureInfo.InvariantCulture, $"{cfg.LimitRateMBps}M"));
            }

            FilenameCleaner.AddYtDlpArgs(a, cfg);

            a.Add("-o");
            a.Add(Path.Combine(outDir, template));
            a.Add("--embed-metadata");
            a.Add("--write-thumbnail");
            a.Add("--convert-thumbnails");
            a.Add("jpg");

            if (job.Mode == "audio")
            {
                a.Add("-x");
                a.Add("--audio-format");
                a.Add("mp3");
            }
            else
            {
                a.Add("-f");
                a.Add(string.Create(CultureInfo.InvariantCulture, $"bv*[height<=?{cfg.MaxHeight}]+ba/b[height<=?{cfg.MaxHeight}]/b"));
                a.Add("--merge-output-format");
                a.Add("mkv");

                if (cfg.DownloadSubtitles)
                {
                    var langs = SafeLangs.IsMatch(cfg.SubtitleLangs ?? string.Empty) ? cfg.SubtitleLangs! : "de,en";
                    a.Add("--write-subs");
                    a.Add("--sub-langs");
                    a.Add(langs);
                    a.Add("--embed-subs");
                }
            }

            a.Add("--");
            a.Add(job.Url);

            using var p = Process.Start(psi) ?? throw new InvalidOperationException("yt-dlp konnte nicht gestartet werden.");
            using var reg = cts.Token.Register(() => { try { p.Kill(true); } catch { /* bereits beendet */ } });

            var errTask = p.StandardError.ReadToEndAsync();
            string? line;
            while ((line = await p.StandardOutput.ReadLineAsync().ConfigureAwait(false)) != null)
            {
                if (line.StartsWith("PROG ", StringComparison.Ordinal)) ParseProgress(job, line[5..]);
            }

            await p.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            var err = (await errTask.ConfigureAwait(false)).Trim();

            if (cts.IsCancellationRequested)
            {
                job.State = JobState.Cancelled;
                PluginLog.Warn($"Abgebrochen: {title}");
                return;
            }

            if (p.ExitCode != 0)
            {
                job.State = JobState.Failed;
                job.Error = err.Length > 500 ? err[^500..] : err;
                PluginLog.Error($"Fehlgeschlagen: {title}: {err}");
                _history.Add(new HistoryEntry(job.Id, title, job.Url, job.Mode, job.MediaType, outDir, "Failed", job.Error, DateTime.UtcNow));
                return;
            }

            job.Progress = 100;
            job.State = JobState.Done;
            PluginLog.Info($"Fertig: {title}");
            _history.Add(new HistoryEntry(job.Id, title, job.Url, job.Mode, job.MediaType, outDir, "Done", null, DateTime.UtcNow));

            if (cfg.ScanAfterDownload)
            {
                try
                {
                    await _libraryManager.ValidateMediaLibrary(new Progress<double>(), CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    PluginLog.Warn("Bibliotheksscan fehlgeschlagen: " + ex.Message);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Download fehlgeschlagen: {Url}", job.Url);
            PluginLog.Error($"Fehlgeschlagen: {title}: {ex.Message}");
            job.State = JobState.Failed;
            job.Error = ex.Message;
            _history.Add(new HistoryEntry(job.Id, title, job.Url, job.Mode, job.MediaType, job.OutputDir ?? string.Empty, "Failed", ex.Message, DateTime.UtcNow));
        }
    }

    /// <summary>
    /// Ermittelt Ausgabeordner und Dateinamen-Template eines Auftrags.
    /// Der Typ-Ordner (z. B. "Serien") wird nur unter dem Standard-Zielordner angelegt. Wählt der Benutzer
    /// selbst einen Zielordner (Bibliothek oder eigener Pfad), landet die Datei direkt dort; der Medientyp
    /// bestimmt dann nur noch das Template. Ein Unterordner wird immer angehängt.
    /// </summary>
    public static string ResolveOutput(Configuration.PluginConfiguration cfg, DownloadJob job, out string template)
    {
        var explicitTarget = !string.IsNullOrWhiteSpace(job.TargetPath);
        var outDir = explicitTarget ? job.TargetPath!.Trim() : cfg.DownloadPath;

        var def = MediaTypes.Parse(cfg.MediaTypes).FirstOrDefault(t => t.Name == job.MediaType);
        template = def != null && def.Template.Length > 0 ? def.Template : cfg.OutputTemplate;

        if (!explicitTarget)
        {
            var typeFolder = MediaTypes.SafeRelative(def?.Folder);
            if (typeFolder.Length > 0) outDir = Path.Combine(outDir, typeFolder);
        }

        var sub = MediaTypes.SafeRelative(job.SubFolder);
        if (sub.Length > 0) outDir = Path.Combine(outDir, sub);
        return outDir;
    }

    private static void ParseProgress(DownloadJob job, string text)
    {
        var parts = text.Split('|');
        var m = Percent.Match(parts[0]);
        if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var pct))
        {
            job.Progress = pct;
        }

        if (parts.Length > 1) job.Speed = Clean(parts[1]);
        if (parts.Length > 2) job.Eta = Clean(parts[2]);

        static string? Clean(string s)
        {
            var t = s.Trim();
            return t.Length == 0 || t.Equals("Unknown", StringComparison.OrdinalIgnoreCase) || t.Equals("N/A", StringComparison.OrdinalIgnoreCase) ? null : t;
        }
    }

    private static SearchItem? ParseSearchLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line) || line[0] != '{') return null;
        try
        {
            using var doc = JsonDocument.Parse(line);
            var r = doc.RootElement;

            string? Str(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            double? Num(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;

            var id = Str("id") ?? string.Empty;
            var url = Str("webpage_url") ?? Str("url");
            if (string.IsNullOrEmpty(url) && id.Length > 0) url = "https://www.youtube.com/watch?v=" + id;
            if (!IsValidUrl(url)) return null;

            var thumb = Str("thumbnail");
            if (thumb == null && r.TryGetProperty("thumbnails", out var th) && th.ValueKind == JsonValueKind.Array && th.GetArrayLength() > 0)
            {
                var last = th[th.GetArrayLength() - 1];
                if (last.TryGetProperty("url", out var tu) && tu.ValueKind == JsonValueKind.String) thumb = tu.GetString();
            }

            return new SearchItem(
                id,
                Str("title") ?? url!,
                Str("channel") ?? Str("uploader"),
                Num("duration"),
                thumb,
                url!,
                Str("extractor_key") ?? Str("ie_key"));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static void EnsureWritable(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            var probe = Path.Combine(path, ".ytdlp-write-test");
            File.WriteAllText(probe, string.Empty);
            File.Delete(probe);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            throw new InvalidOperationException(
                $"Keine Schreibrechte auf '{path}' für den Benutzer '{Environment.UserName}' (Jellyfin). Rechte bzw. Mount prüfen.");
        }
    }

    private void AddJsRuntime(IList<string> args)
    {
        var deno = _tools.ResolveDeno();
        if (deno != null)
        {
            args.Add("--js-runtimes");
            args.Add("deno:" + deno);
        }
    }

    private static ProcessStartInfo NewStartInfo(string exe) => new(exe)
    {
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
        CreateNoWindow = true
    };
}
