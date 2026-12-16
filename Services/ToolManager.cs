using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Jellyfin.Plugin.YtDlpDownloader.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.MediaEncoding;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.YtDlpDownloader.Services;

public record ToolStatus(string Name, string? Path, string? Installed, string? Latest, bool Managed, bool UpdateAvailable);

/// <summary>Lädt yt-dlp, deno und ffmpeg herunter und hält sie aktuell (nur Linux x64/arm64).</summary>
public class ToolManager
{
    public static readonly string[] ToolNames = { "yt-dlp", "deno", "ffmpeg" };

    private static readonly HttpClient Http = CreateClient();

    private readonly string _dir;
    private readonly IMediaEncoder _encoder;
    private readonly ILogger<ToolManager> _log;
    private readonly ConcurrentDictionary<string, string> _installed = new();
    private readonly ConcurrentDictionary<string, string> _latest = new();
    private readonly object _gate = new();
    private DateTime _latestChecked = DateTime.MinValue;

    public ToolManager(IApplicationPaths paths, IMediaEncoder encoder, ILogger<ToolManager> log)
    {
        _dir = Path.Combine(paths.DataPath, "ytdlp-tools");
        _encoder = encoder;
        _log = log;
    }

    public bool Busy { get; private set; }

    public string Message { get; private set; } = string.Empty;

    private static PluginConfiguration Cfg => Plugin.Instance!.Configuration;

    private string Managed(string name) => Path.Combine(_dir, name);

    // ---------- Pfade, die der Downloader verwendet ----------

    public string ResolveYtDlp()
    {
        if (Cfg.UseManagedTools && File.Exists(Managed("yt-dlp"))) return Managed("yt-dlp");
        return Cfg.YtDlpPath;
    }

    /// <summary>Gibt nur einen Pfad zurück, wenn deno vom Plugin installiert wurde; sonst sucht yt-dlp selbst im PATH.</summary>
    public string? ResolveDeno() => Cfg.UseManagedTools && File.Exists(Managed("deno")) ? Managed("deno") : null;

    public string ResolveFfmpeg()
    {
        if (Cfg.UseManagedTools && File.Exists(Managed("ffmpeg"))) return Managed("ffmpeg");
        return string.IsNullOrWhiteSpace(Cfg.FfmpegPath) ? _encoder.EncoderPath : Cfg.FfmpegPath;
    }

    // ---------- Status ----------

    public async Task<List<ToolStatus>> GetStatusAsync(bool refresh, CancellationToken ct)
    {
        if (refresh || DateTime.UtcNow - _latestChecked > TimeSpan.FromHours(6))
        {
            await RefreshLatestAsync(ct).ConfigureAwait(false);
        }

        var list = new List<ToolStatus>();
        foreach (var t in ToolNames)
        {
            var path = PathFor(t);
            var installed = await InstalledAsync(t, path, ct).ConfigureAwait(false);
            _latest.TryGetValue(t, out var latest);
            list.Add(new ToolStatus(t, path, installed, latest, path.StartsWith(_dir, StringComparison.Ordinal),
                latest != null && installed != null && installed != latest));
        }

        return list;
    }

    private string PathFor(string tool) => tool switch
    {
        "yt-dlp" => ResolveYtDlp(),
        "deno" => ResolveDeno() ?? "deno",
        _ => ResolveFfmpeg()
    };

    private async Task<string?> InstalledAsync(string tool, string path, CancellationToken ct)
    {
        if (_installed.TryGetValue(tool, out var cached)) return cached;

        var line = await RunVersionAsync(path, tool == "ffmpeg" ? "-version" : "--version", ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(line)) return null;

        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var version = tool switch
        {
            "deno" => parts.Length > 1 ? parts[1] : line,
            "ffmpeg" => parts.Length > 2 ? parts[2] : line,
            _ => line
        };
        _installed[tool] = version;
        return version;
    }

    private static async Task<string?> RunVersionAsync(string exe, string arg, CancellationToken ct)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            var psi = new ProcessStartInfo(exe) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            psi.ArgumentList.Add(arg);
            using var p = Process.Start(psi);
            if (p == null) return null;
            var output = await p.StandardOutput.ReadToEndAsync(timeout.Token).ConfigureAwait(false);
            return output.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();
        }
        catch
        {
            return null;
        }
    }

    private async Task RefreshLatestAsync(CancellationToken ct)
    {
        _latestChecked = DateTime.UtcNow;
        await TryLatestAsync("yt-dlp", "yt-dlp/yt-dlp", ct).ConfigureAwait(false);
        await TryLatestAsync("deno", "denoland/deno", ct).ConfigureAwait(false);
    }

    private async Task TryLatestAsync(string tool, string repo, CancellationToken ct)
    {
        try
        {
            using var doc = JsonDocument.Parse(await Http.GetStringAsync($"https://api.github.com/repos/{repo}/releases/latest", ct).ConfigureAwait(false));
            var tag = doc.RootElement.GetProperty("tag_name").GetString();
            if (!string.IsNullOrEmpty(tag)) _latest[tool] = tag.TrimStart('v');
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Neueste Version von {Tool} konnte nicht ermittelt werden.", tool);
        }
    }

    // ---------- Installieren / Aktualisieren ----------

    /// <summary>Startet im Hintergrund; false, wenn bereits eine Aktualisierung läuft.</summary>
    public bool StartUpdate(string[] tools, bool onlyOutdated)
    {
        if (!TryBegin()) return false;
        _ = Task.Run(() => RunCoreAsync(tools, onlyOutdated, CancellationToken.None));
        return true;
    }

    /// <summary>Für die geplante Aufgabe: yt-dlp und deno aktualisieren, falls veraltet oder fehlend.</summary>
    public async Task UpdateOutdatedAsync(CancellationToken ct)
    {
        if (!TryBegin()) return;
        await RunCoreAsync(new[] { "yt-dlp", "deno" }, true, ct).ConfigureAwait(false);
    }

    private bool TryBegin()
    {
        lock (_gate)
        {
            if (Busy) return false;
            Busy = true;
            return true;
        }
    }

    private async Task RunCoreAsync(string[] tools, bool onlyOutdated, CancellationToken ct)
    {
        var errors = new List<string>();
        try
        {
            Directory.CreateDirectory(_dir);
            Message = "Prüfe neueste Versionen …";
            await RefreshLatestAsync(ct).ConfigureAwait(false);
            _installed.Clear();

            foreach (var t in tools.Where(x => ToolNames.Contains(x)))
            {
                try
                {
                    if (onlyOutdated && !await NeedsUpdateAsync(t, ct).ConfigureAwait(false)) continue;
                    Message = $"{t}: wird heruntergeladen …";
                    PluginLog.Info($"{t}: Download startet");
                    await InstallAsync(t, ct).ConfigureAwait(false);
                    _installed.TryRemove(t, out _);
                    PluginLog.Info($"{t}: installiert");
                }
                catch (Exception ex)
                {
                    _log.LogError(ex, "Installation von {Tool} fehlgeschlagen.", t);
                    errors.Add($"{t}: {ex.Message}");
                    PluginLog.Error($"{t}: {ex.Message}");
                }
            }

            Message = errors.Count == 0 ? "Fertig." : string.Join(" | ", errors);
        }
        finally
        {
            _installed.Clear();
            Busy = false;
        }
    }

    private async Task<bool> NeedsUpdateAsync(string tool, CancellationToken ct)
    {
        var installed = await InstalledAsync(tool, PathFor(tool), ct).ConfigureAwait(false);
        if (installed == null) return true;
        return _latest.TryGetValue(tool, out var latest) && latest != installed;
    }

    private async Task InstallAsync(string tool, CancellationToken ct)
    {
        var arch = RuntimeInformation.ProcessArchitecture;
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Linux) || (arch != Architecture.X64 && arch != Architecture.Arm64))
        {
            throw new PlatformNotSupportedException("Automatische Installation nur unter Linux x64/arm64.");
        }

        var arm = arch == Architecture.Arm64;
        switch (tool)
        {
            case "yt-dlp": await InstallYtDlpAsync(arm, ct).ConfigureAwait(false); break;
            case "deno": await InstallDenoAsync(arm, ct).ConfigureAwait(false); break;
            case "ffmpeg": await InstallFfmpegAsync(arm, ct).ConfigureAwait(false); break;
            default: throw new ArgumentException("Unbekanntes Tool: " + tool);
        }
    }

    private async Task InstallYtDlpAsync(bool arm, CancellationToken ct)
    {
        var asset = arm ? "yt-dlp_linux_aarch64" : "yt-dlp_linux";
        const string baseUrl = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/";
        var tmp = Managed("yt-dlp") + ".download";

        await DownloadAsync(baseUrl + asset, tmp, ct).ConfigureAwait(false);

        var sums = await Http.GetStringAsync(baseUrl + "SHA2-256SUMS", ct).ConfigureAwait(false);
        var expected = sums.Split('\n')
            .Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .FirstOrDefault(p => p.Length == 2 && p[1].Trim().TrimStart('*') == asset)?[0];

        string actual;
        await using (var fs = File.OpenRead(tmp))
        {
            actual = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct).ConfigureAwait(false));
        }

        if (expected == null || !string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(tmp);
            throw new InvalidOperationException("SHA-256-Prüfsumme von yt-dlp stimmt nicht.");
        }

        MakeExecutableAndMove(tmp, Managed("yt-dlp"));
    }

    private async Task InstallDenoAsync(bool arm, CancellationToken ct)
    {
        var asset = arm ? "deno-aarch64-unknown-linux-gnu.zip" : "deno-x86_64-unknown-linux-gnu.zip";
        var zipPath = Managed("deno") + ".zip";
        var tmp = Managed("deno") + ".download";

        await DownloadAsync("https://github.com/denoland/deno/releases/latest/download/" + asset, zipPath, ct).ConfigureAwait(false);
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            var entry = zip.GetEntry("deno") ?? throw new InvalidOperationException("deno nicht im Archiv gefunden.");
            entry.ExtractToFile(tmp, true);
        }
        finally
        {
            File.Delete(zipPath);
        }

        MakeExecutableAndMove(tmp, Managed("deno"));
    }

    private async Task InstallFfmpegAsync(bool arm, CancellationToken ct)
    {
        var asset = arm ? "ffmpeg-master-latest-linuxarm64-gpl.tar.xz" : "ffmpeg-master-latest-linux64-gpl.tar.xz";
        var work = Path.Combine(_dir, "ffmpeg-tmp");
        if (Directory.Exists(work)) Directory.Delete(work, true);
        Directory.CreateDirectory(work);

        try
        {
            var archive = Path.Combine(work, asset);
            await DownloadAsync("https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/" + asset, archive, ct).ConfigureAwait(false);

            var psi = new ProcessStartInfo("tar") { RedirectStandardError = true, UseShellExecute = false };
            psi.ArgumentList.Add("-xJf");
            psi.ArgumentList.Add(archive);
            psi.ArgumentList.Add("-C");
            psi.ArgumentList.Add(work);
            using (var p = Process.Start(psi) ?? throw new InvalidOperationException("tar konnte nicht gestartet werden (xz-utils installiert?)."))
            {
                var err = await p.StandardError.ReadToEndAsync(ct).ConfigureAwait(false);
                await p.WaitForExitAsync(ct).ConfigureAwait(false);
                if (p.ExitCode != 0) throw new InvalidOperationException("Entpacken fehlgeschlagen: " + err.Trim());
            }

            foreach (var name in new[] { "ffmpeg", "ffprobe" })
            {
                var found = Directory.EnumerateFiles(work, name, SearchOption.AllDirectories).FirstOrDefault()
                            ?? throw new InvalidOperationException(name + " nicht im Archiv gefunden.");
                var tmp = Managed(name) + ".download";
                File.Copy(found, tmp, true);
                MakeExecutableAndMove(tmp, Managed(name));
            }
        }
        finally
        {
            try { Directory.Delete(work, true); } catch { /* aufräumen ist optional */ }
        }
    }

    private static async Task DownloadAsync(string url, string dest, CancellationToken ct)
    {
        using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        await using var src = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await using var dst = File.Create(dest);
        await src.CopyToAsync(dst, ct).ConfigureAwait(false);
    }

    private static void MakeExecutableAndMove(string tmp, string dest)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(tmp,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        }
        File.Move(tmp, dest, true);
    }

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(20) };
        c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Jellyfin.Plugin.YtDlpDownloader", "0.2"));
        return c;
    }
}
