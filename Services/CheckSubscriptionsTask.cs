using MediaBrowser.Model.Tasks;

namespace Jellyfin.Plugin.YtDlpDownloader.Services;

public class CheckSubscriptionsTask : IScheduledTask
{
    private readonly SubscriptionService _subscriptions;

    public CheckSubscriptionsTask(SubscriptionService subscriptions) => _subscriptions = subscriptions;

    public string Name => "Abos auf neue Videos prüfen";

    public string Key => "YtDlpDownloaderCheckSubscriptions";

    public string Description => "Prüft die aktiven Abos des yt-dlp Downloaders auf neue Videos und reiht sie zum Download ein.";

    public string Category => "yt-dlp Downloader";

    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        await _subscriptions.CheckAsync(null, cancellationToken).ConfigureAwait(false);
        progress.Report(100);
    }

    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
    {
        yield return new TaskTriggerInfo
        {
            Type = TaskTriggerInfoType.IntervalTrigger,
            IntervalTicks = TimeSpan.FromHours(6).Ticks
        };
    }
}
