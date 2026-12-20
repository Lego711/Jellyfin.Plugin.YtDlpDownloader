using System.Net.Mime;
using Jellyfin.Plugin.YtDlpDownloader.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.YtDlpDownloader.Api;

public record UrlRequest(string Url, string? Mode, string? Title, string? TargetPath, string? MediaType, string? SubFolder);

public record ToolsRequest(string[]? Tools, bool? OnlyOutdated);

public record PathRequest(string? Path);

public record CleanPreviewRequest(string? Title, bool? CleanEmojis, bool? CleanPipes, string? RemovePhrases);

public record SubscriptionRequest(
    Guid? Id,
    string? Name,
    string Url,
    string? Mode,
    string? MediaType,
    string? SubFolder,
    string? TargetPath,
    bool? Enabled,
    int? InitialCount,
    int? MaxPerRun,
    int? MinDurationMinutes,
    string? TitleContains,
    string? TitleExcludes);

[ApiController]
[Authorize(Policy = "RequiresElevation")]
[Route("YtDlp")]
[Produces(MediaTypeNames.Application.Json)]
public class YtDlpController : ControllerBase
{
    private readonly DownloadService _service;
    private readonly ToolManager _tools;
    private readonly HistoryStore _history;
    private readonly SubscriptionStore _subStore;
    private readonly SubscriptionService _subs;

    public YtDlpController(DownloadService service, ToolManager tools, HistoryStore history, SubscriptionStore subStore, SubscriptionService subs)
    {
        _service = service;
        _tools = tools;
        _history = history;
        _subStore = subStore;
        _subs = subs;
    }

    // ---------- Suche ----------

    [HttpGet("Search")]
    public async Task<ActionResult> Search([FromQuery] string? q, [FromQuery] int limit = 10, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(q)) return BadRequest("Suchbegriff fehlt.");
        try
        {
            var items = await _service.SearchAsync(q.Trim(), limit, ct);
            var done = _history.DoneKeys();
            return Ok(items.Select(i => new
            {
                id = i.Id,
                title = i.Title,
                channel = i.Channel,
                duration = i.Duration,
                thumbnail = i.Thumbnail,
                url = i.Url,
                site = i.Site,
                downloaded = done.Contains(HistoryStore.Key(i.Url))
            }));
        }
        catch (OperationCanceledException)
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout, "Die Suche hat zu lange gedauert oder wurde abgebrochen.");
        }
        catch (Exception ex)
        {
            return StatusCode(StatusCodes.Status502BadGateway, ex.Message);
        }
    }

    // ---------- Downloads ----------

    [HttpPost("Download")]
    public ActionResult Download([FromBody] UrlRequest req)
    {
        if (!DownloadService.IsValidUrl(req.Url)) return BadRequest("Ungültige URL (nur http/https).");

        string? target = null;
        if (!string.IsNullOrWhiteSpace(req.TargetPath))
        {
            if (!Path.IsPathRooted(req.TargetPath)) return BadRequest("Der Zielpfad muss absolut sein (z. B. /media/youtube).");
            target = Path.GetFullPath(req.TargetPath.Trim());
        }

        var job = _service.Enqueue(req.Url, req.Mode ?? "video", req.Title, target, req.MediaType, req.SubFolder);
        return Ok(new { id = job.Id });
    }

    [HttpGet("Jobs")]
    public ActionResult Jobs() => Ok(_service.Jobs.Select(j => new
    {
        id = j.Id,
        title = j.Title ?? j.Url,
        mode = j.Mode,
        state = j.State.ToString(),
        progress = j.Progress,
        speed = j.Speed,
        eta = j.Eta,
        folder = j.OutputDir,
        error = j.Error,
        created = j.Created
    }));

    [HttpDelete("Jobs/{id}")]
    public ActionResult Cancel(Guid id) => _service.Cancel(id) ? NoContent() : NotFound();

    [HttpGet("Types")]
    public ActionResult Types() =>
        Ok(MediaTypes.Parse(Plugin.Instance!.Configuration.MediaTypes).Select(t => t.Name));

    // ---------- Verlauf ----------

    [HttpGet("History")]
    public ActionResult History() => Ok(_history.List().Select(h => new
    {
        id = h.Id,
        title = h.Title,
        url = h.Url,
        mode = h.Mode,
        mediaType = h.MediaType,
        folder = h.Folder,
        state = h.State,
        error = h.Error,
        finished = h.Finished
    }));

    [HttpDelete("History/{id}")]
    public ActionResult RemoveHistory(Guid id) => _history.Remove(id) ? NoContent() : NotFound();

    [HttpDelete("History")]
    public ActionResult ClearHistory()
    {
        _history.Clear();
        return NoContent();
    }

    // ---------- Logs ----------

    [HttpGet("Log")]
    public ActionResult Log([FromQuery] int lines = 300) =>
        Ok(PluginLog.Tail(lines).Select(l => new { time = l.Time, level = l.Level, message = l.Message }));

    [HttpDelete("Log")]
    public ActionResult ClearLog()
    {
        PluginLog.Clear();
        return NoContent();
    }

    // ---------- Abos ----------

    [HttpGet("Subscriptions")]
    public ActionResult Subscriptions() => Ok(new
    {
        checking = _subs.Checking,
        items = _subStore.All().OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).Select(s => new
        {
            id = s.Id,
            name = s.Name,
            url = s.Url,
            mode = s.Mode,
            mediaType = s.MediaType,
            subFolder = s.SubFolder,
            targetPath = s.TargetPath,
            enabled = s.Enabled,
            initialCount = s.InitialCount,
            maxPerRun = s.MaxPerRun,
            minDurationMinutes = s.MinDurationMinutes,
            titleContains = s.TitleContains,
            titleExcludes = s.TitleExcludes,
            lastCheck = s.LastCheck,
            lastResult = s.LastResult,
            seenCount = s.Seen.Count
        })
    });

    [HttpPost("Subscriptions")]
    public ActionResult SaveSubscription([FromBody] SubscriptionRequest req)
    {
        if (!DownloadService.IsValidUrl(req.Url)) return BadRequest("Ungültige URL (nur http/https).");

        string? target = null;
        if (!string.IsNullOrWhiteSpace(req.TargetPath))
        {
            if (!Path.IsPathRooted(req.TargetPath)) return BadRequest("Der Zielpfad muss absolut sein (z. B. /media/youtube).");
            target = Path.GetFullPath(req.TargetPath.Trim());
        }

        var url = SubscriptionService.NormalizeUrl(req.Url);
        var sub = req.Id is Guid id ? _subStore.Get(id) : null;
        if (req.Id != null && sub == null) return NotFound();

        if (sub == null)
        {
            sub = new Subscription();
        }
        else if (!string.Equals(sub.Url, url, StringComparison.Ordinal))
        {
            // Andere Quelle: wie ein neues Abo behandeln.
            sub.Seen.Clear();
            sub.LastCheck = null;
            sub.LastResult = null;
        }

        sub.Url = url;
        sub.Name = string.IsNullOrWhiteSpace(req.Name) ? SubscriptionService.DefaultName(url) : req.Name.Trim();
        sub.Mode = req.Mode == "audio" ? "audio" : "video";
        sub.MediaType = string.IsNullOrWhiteSpace(req.MediaType) ? null : req.MediaType;
        sub.SubFolder = string.IsNullOrWhiteSpace(req.SubFolder) ? null : req.SubFolder.Trim();
        sub.TargetPath = target;
        sub.Enabled = req.Enabled ?? true;
        sub.InitialCount = Math.Clamp(req.InitialCount ?? 0, 0, 50);
        sub.MaxPerRun = Math.Clamp(req.MaxPerRun ?? 5, 1, 50);
        sub.MinDurationMinutes = Math.Clamp(req.MinDurationMinutes ?? 0, 0, 600);
        sub.TitleContains = string.IsNullOrWhiteSpace(req.TitleContains) ? null : req.TitleContains.Trim();
        sub.TitleExcludes = string.IsNullOrWhiteSpace(req.TitleExcludes) ? null : req.TitleExcludes.Trim();
        _subStore.Upsert(sub);
        return Ok(new { id = sub.Id });
    }

    [HttpDelete("Subscriptions/{id}")]
    public ActionResult DeleteSubscription(Guid id) => _subStore.Remove(id) ? NoContent() : NotFound();

    [HttpPost("Subscriptions/Check")]
    public ActionResult CheckSubscriptions([FromQuery] Guid? id) =>
        _subs.StartCheck(id) ? Accepted() : Conflict("Es läuft bereits eine Prüfung.");

    // ---------- Dateinamen ----------

    [HttpPost("CleanPreview")]
    public ActionResult CleanPreview([FromBody] CleanPreviewRequest req)
    {
        var cfg = Plugin.Instance!.Configuration;
        var preview = new Configuration.PluginConfiguration
        {
            CleanFilenames = true,
            CleanEmojis = req.CleanEmojis ?? cfg.CleanEmojis,
            CleanPipes = req.CleanPipes ?? cfg.CleanPipes,
            RemovePhrases = req.RemovePhrases ?? cfg.RemovePhrases
        };
        return Ok(new { result = FilenameCleaner.Clean(req.Title ?? string.Empty, preview) });
    }

    // ---------- Über ----------

    [HttpGet("About")]
    public ActionResult About() => Ok(new
    {
        version = typeof(Plugin).Assembly.GetName().Version?.ToString() ?? "unbekannt"
    });

    // ---------- Pfad prüfen ----------

    [HttpPost("CheckPath")]
    public ActionResult CheckPath([FromBody] PathRequest req)
    {
        var (ok, message) = DownloadService.CheckPath(req.Path);
        return Ok(new { ok, message });
    }

    // ---------- Tools ----------

    [HttpGet("Tools")]
    public async Task<ActionResult> Tools([FromQuery] bool refresh, CancellationToken ct)
    {
        var list = await _tools.GetStatusAsync(refresh, ct);
        return Ok(new
        {
            busy = _tools.Busy,
            message = _tools.Message,
            tools = list.Select(t => new
            {
                name = t.Name,
                path = t.Path,
                installed = t.Installed,
                latest = t.Latest,
                managed = t.Managed,
                updateAvailable = t.UpdateAvailable
            })
        });
    }

    [HttpPost("Tools/Update")]
    public ActionResult UpdateTools([FromBody] ToolsRequest req)
    {
        var names = (req.Tools is { Length: > 0 } ? req.Tools : new[] { "yt-dlp", "deno" })
            .Where(t => ToolManager.ToolNames.Contains(t)).ToArray();
        return _tools.StartUpdate(names, req.OnlyOutdated ?? false) ? Accepted() : Conflict("Es läuft bereits eine Aktualisierung.");
    }
}
