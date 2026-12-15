using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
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
    public JobState State { get; set; } = JobState.Queued;
    public double Progress { get; set; }
    public string? Error { get; set; }
    public DateTime Created { get; } = DateTime.UtcNow;
    internal CancellationTokenSource Cts { get; } = new();
}

public class DownloadService : BackgroundService
{
    private readonly Channel<DownloadJob> _queue = Channel.CreateUnbounded<DownloadJob>();
    private readonly ConcurrentDictionary<Guid, DownloadJob> _jobs = new();
    private readonly ILibraryManager _libraryManager;
    private readonly ToolManager _tools;
    private readonly ILogger<DownloadService> _logger;

    public DownloadService(ILibraryManager libraryManager, ToolManager tools, ILogger<DownloadService> logger)
    {
        _libraryManager = libraryManager;
        _tools = tools;
        _logger = logger;
    }

    public IReadOnlyList<DownloadJob> Jobs => _jobs.Values.OrderByDescending(j => j.Created).Take(50).ToList();

    public static bool IsValidUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps);

    public DownloadJob Enqueue(string url, string mode, string? title)
    {
        var job = new DownloadJob { Url = url, Mode = mode == "audio" ? "audio" : "video", Title = title };
        _jobs[job.Id] = job;
        _queue.Writer.TryWrite(job);
        return job;
    }

    public bool Cancel(Guid id)
    {
        if (!_jobs.TryGetValue(id, out var job)) return false;
        job.Cts.Cancel();
        if (job.State == JobState.Queued) job.State = JobState.Cancelled;
        return true;
    }

    public async Task<object> GetInfoAsync(string url, CancellationToken ct)
    {
        var psi = NewStartInfo(_tools.ResolveYtDlp());
        AddJsRuntime(psi.ArgumentList);
        psi.ArgumentList.Add("-J");
        psi.ArgumentList.Add("--no-playlist");
        psi.ArgumentList.Add("--no-warnings");
        psi.ArgumentList.Add("--");
        psi.ArgumentList.Add(url);

        using var p = Process.Start(psi) ?? throw new InvalidOperationException("yt-dlp konnte nicht gestartet werden.");
        var stdout = p.StandardOutput.ReadToEndAsync(ct);
        var stderr = p.StandardError.ReadToEndAsync(ct);
        await p.WaitForExitAsync(ct).ConfigureAwait(false);
        if (p.ExitCode != 0)
        {
            throw new InvalidOperationException((await stderr.ConfigureAwait(false)).Trim());
        }

        using var doc = JsonDocument.Parse(await stdout.ConfigureAwait(false));
        var r = doc.RootElement;
        string? Str(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        double? Num(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;

        return new
        {
            title = Str("title"),
            uploader = Str("uploader"),
            thumbnail = Str("thumbnail"),
            duration = Num("duration"),
            site = Str("extractor_key")
        };
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in _queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            if (job.State == JobState.Cancelled) continue;
            await RunJobAsync(job, stoppingToken).ConfigureAwait(false);
        }
    }

    private async Task RunJobAsync(DownloadJob job, CancellationToken stoppingToken)
    {
        var cfg = Plugin.Instance!.Configuration;
        job.State = JobState.Running;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, job.Cts.Token);

        try
        {
            Directory.CreateDirectory(cfg.DownloadPath);

            var psi = NewStartInfo(_tools.ResolveYtDlp());
            var a = psi.ArgumentList;
            AddJsRuntime(a);
            a.Add("--newline");
            a.Add("--progress-template");
            a.Add("download:PROG %(progress._percent_str)s");
            if (!cfg.AllowPlaylists) a.Add("--no-playlist");
            var ffmpeg = _tools.ResolveFfmpeg();
            if (!string.IsNullOrWhiteSpace(ffmpeg)) { a.Add("--ffmpeg-location"); a.Add(ffmpeg); }
            a.Add("-o");
            a.Add(Path.Combine(cfg.DownloadPath, cfg.OutputTemplate));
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
            }

            a.Add("--");
            a.Add(job.Url);

            using var p = Process.Start(psi) ?? throw new InvalidOperationException("yt-dlp konnte nicht gestartet werden.");
            using var reg = cts.Token.Register(() => { try { p.Kill(true); } catch { /* bereits beendet */ } });

            var errTask = p.StandardError.ReadToEndAsync();
            string? line;
            while ((line = await p.StandardOutput.ReadLineAsync().ConfigureAwait(false)) != null)
            {
                if (line.StartsWith("PROG ", StringComparison.Ordinal)
                    && double.TryParse(line[5..].Trim().TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out var pct))
                {
                    job.Progress = pct;
                }
            }

            await p.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            var err = (await errTask.ConfigureAwait(false)).Trim();

            if (cts.IsCancellationRequested) { job.State = JobState.Cancelled; return; }
            if (p.ExitCode != 0) { job.State = JobState.Failed; job.Error = err.Length > 500 ? err[^500..] : err; return; }

            job.Progress = 100;
            job.State = JobState.Done;
            await _libraryManager.ValidateMediaLibrary(new Progress<double>(), CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Download fehlgeschlagen: {Url}", job.Url);
            job.State = JobState.Failed;
            job.Error = ex.Message;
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
