using Jellyfin.Plugin.YtDlpDownloader.Services;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.YtDlpDownloader;

public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<HistoryStore>();
        serviceCollection.AddSingleton<ToolManager>();
        serviceCollection.AddSingleton<DownloadService>();
        serviceCollection.AddSingleton<SubscriptionStore>();
        serviceCollection.AddSingleton<SubscriptionService>();
        serviceCollection.AddHostedService(sp => sp.GetRequiredService<DownloadService>());
    }
}
