using System.Net.Mime;
using Jellyfin.Plugin.YtDlpDownloader.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.YtDlpDownloader.Api;

public record UrlRequest(string Url, string? Mode, string? Title);

public record ToolsRequest(string[]? Tools, bool? OnlyOutdated);

[ApiController]
[Authorize(Policy = "RequiresElevation")]
[Route("YtDlp")]
[Produces(MediaTypeNames.Application.Json)]
public class YtDlpController : ControllerBase
{
    private readonly DownloadService _service;
    private readonly ToolManager _tools;

    public YtDlpController(DownloadService service, ToolManager tools)
    {
        _service = service;
        _tools = tools;
    }

    [HttpPost("Info")]
    public async Task<ActionResult> Info([FromBody] UrlRequest req, CancellationToken ct)
    {
        if (!DownloadService.IsValidUrl(req.Url)) return BadRequest("Ungültige URL (nur http/https).");
        try { return Ok(await _service.GetInfoAsync(req.Url, ct)); }
        catch (Exception ex) { return StatusCode(StatusCodes.Status502BadGateway, ex.Message); }
    }

    [HttpPost("Download")]
    public ActionResult Download([FromBody] UrlRequest req)
    {
        if (!DownloadService.IsValidUrl(req.Url)) return BadRequest("Ungültige URL (nur http/https).");
        var job = _service.Enqueue(req.Url, req.Mode ?? "video", req.Title);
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
        error = j.Error
    }));

    [HttpGet("Tools")]
    public async Task<ActionResult> Tools([FromQuery] bool refresh, CancellationToken ct) =>
        Ok(new { busy = _tools.Busy, message = _tools.Message, tools = await _tools.GetStatusAsync(refresh, ct) });

    [HttpPost("Tools/Update")]
    public ActionResult UpdateTools([FromBody] ToolsRequest req)
    {
        var names = (req.Tools is { Length: > 0 } ? req.Tools : new[] { "yt-dlp", "deno" })
            .Where(t => ToolManager.ToolNames.Contains(t)).ToArray();
        return _tools.StartUpdate(names, req.OnlyOutdated ?? false) ? Accepted() : Conflict("Es läuft bereits eine Aktualisierung.");
    }

    [HttpDelete("Jobs/{id}")]
    public ActionResult Cancel(Guid id) => _service.Cancel(id) ? NoContent() : NotFound();
}
