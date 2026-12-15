using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.YtDlpDownloader.Configuration;

public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Vom Plugin verwaltete Tools (yt-dlp, deno, ffmpeg) bevorzugen.</summary>
    public bool UseManagedTools { get; set; } = true;

    /// <summary>yt-dlp und deno täglich per geplanter Aufgabe aktualisieren.</summary>
    public bool AutoUpdateTools { get; set; } = true;

    /// <summary>Nur relevant, wenn UseManagedTools aus ist oder noch nichts installiert wurde.</summary>
    public string YtDlpPath { get; set; } = "/usr/local/bin/yt-dlp";

    /// <summary>Leer = ffmpeg von Jellyfin verwenden.</summary>
    public string FfmpegPath { get; set; } = string.Empty;

    /// <summary>Zielordner, muss für den Benutzer "jellyfin" beschreibbar und Teil einer Bibliothek sein.</summary>
    public string DownloadPath { get; set; } = "/media/downloads";

    /// <summary>yt-dlp Output-Template relativ zum Zielordner.</summary>
    public string OutputTemplate { get; set; } = "%(uploader)s/%(title)s [%(id)s].%(ext)s";

    public int MaxHeight { get; set; } = 1080;

    public bool AllowPlaylists { get; set; }
}
