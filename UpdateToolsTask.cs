using MediaBrowser.Model.Tasks;

namespace Jellyfin.Plugin.YtDlpDownloader.Services;

public class UpdateToolsTask : IScheduledTask
{
    private readonly ToolManager _tools;

    public UpdateToolsTask(ToolManager tools) => _tools = tools;

    public string Name => "yt-dlp und deno aktualisieren";

    public string Key => "YtDlpDownloaderUpdateTools";

    public string Description => "Prüft auf neue Versionen von yt-dlp und deno und aktualisiert sie (wenn in den Plugin-Einstellungen aktiviert).";

    public string Category => "yt-dlp Downloader";

    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        var cfg = Plugin.Instance!.Configuration;
        if (cfg.UseManagedTools && cfg.AutoUpdateTools)
        {
            await _tools.UpdateOutdatedAsync(cancellationToken).ConfigureAwait(false);
        }

        progress.Report(100);
    }

    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
    {
        yield return new TaskTriggerInfo
        {
            Type = TaskTriggerInfoType.DailyTrigger,
            TimeOfDayTicks = TimeSpan.FromHours(4).Ticks
        };
    }
}
