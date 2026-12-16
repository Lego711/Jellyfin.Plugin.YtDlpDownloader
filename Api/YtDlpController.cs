using System.Net.Mime;
using Jellyfin.Plugin.YtDlpDownloader.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.YtDlpDownloader.Api;

public record UrlRequest(string Url, string? Mode, string? Title, string? TargetPath, string? MediaType, string? SubFolder);

public record ToolsRequest(string[]? Tools, bool? OnlyOutdated);

public record PathRequest(string? Path);

[ApiController]
[Authorize(Policy = "RequiresElevation")]
[Route("YtDlp")]
[Produces(MediaTypeNames.Application.Json)]
public class YtDlpController : ControllerBase
{
    private readonly DownloadService _service;
    private readonly ToolManager _tools;
    private readonly HistoryStore _history;

    public YtDlpController(DownloadService service, ToolManager tools, HistoryStore history)
    {
        _service = service;
        _tools = tools;
        _history = history;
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
