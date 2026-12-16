using System.Globalization;
using Jellyfin.Plugin.YtDlpDownloader.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.YtDlpDownloader;

public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    public static Plugin? Instance { get; private set; }

    public override string Name => "yt-dlp Downloader";

    public override Guid Id => Guid.Parse("b7a1f3c2-5d4e-4c8a-9e61-3f2a7d9c1e55");

    public IEnumerable<PluginPageInfo> GetPages()
    {
        var ns = GetType().Namespace;

        // Oberfläche (Vue): Seite plus zugehöriges JavaScript-Modul
        yield return new PluginPageInfo
        {
            Name = Name,
            EmbeddedResourcePath = string.Format(CultureInfo.InvariantCulture, "{0}.Configuration.Web.configPageVue.html", ns),
            EnableInMainMenu = true,
            MenuSection = "server",
            MenuIcon = "download"
        };

        yield return new PluginPageInfo
        {
            Name = "YtDlpDownloaderVue.js",
            EmbeddedResourcePath = string.Format(CultureInfo.InvariantCulture, "{0}.Configuration.Web.YtDlpDownloaderVue.js", ns)
        };
    }
}
