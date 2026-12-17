using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.YtDlpDownloader.Configuration;

public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Einrichtungs-Assistent wurde abgeschlossen oder übersprungen.</summary>
    public bool WizardCompleted { get; set; }

    /// <summary>Vom Plugin verwaltete Tools (yt-dlp, deno, ffmpeg) bevorzugen.</summary>
    public bool UseManagedTools { get; set; } = true;

    /// <summary>yt-dlp und deno täglich per geplanter Aufgabe aktualisieren.</summary>
    public bool AutoUpdateTools { get; set; } = true;

    /// <summary>Nur relevant, wenn UseManagedTools aus ist oder noch nichts installiert wurde.</summary>
    public string YtDlpPath { get; set; } = "/usr/local/bin/yt-dlp";

    /// <summary>Leer = ffmpeg von Jellyfin verwenden.</summary>
    public string FfmpegPath { get; set; } = string.Empty;

    /// <summary>Standard-Zielordner, muss für den Benutzer "jellyfin" beschreibbar und Teil einer Bibliothek sein.</summary>
    public string DownloadPath { get; set; } = "/media/downloads";

    /// <summary>yt-dlp Output-Template relativ zum Zielordner.</summary>
    public string OutputTemplate { get; set; } = "%(uploader)s/%(title)s [%(id)s].%(ext)s";

    /// <summary>Medientypen, eine pro Zeile: Name|Ordner|Template (Template optional, sonst Standard-Template).</summary>
    public string MediaTypes { get; set; } =
        "Film|Filme|%(title)s [%(id)s]/%(title)s [%(id)s].%(ext)s\n" +
        "Serie|Serien|%(title)s [%(id)s].%(ext)s\n" +
        "Konzert / Musikvideo|Konzerte|%(uploader)s/%(title)s [%(id)s].%(ext)s\n" +
        "Sonstiges (YouTube)|YouTube|%(uploader)s/%(title)s [%(id)s].%(ext)s\n" +
        "Musik / Audio|Musik|%(uploader)s/%(title)s [%(id)s].%(ext)s";

    public int MaxHeight { get; set; } = 1080;

    public bool AllowPlaylists { get; set; }

    /// <summary>Anzahl gleichzeitiger Downloads (1-5).</summary>
    public int MaxParallel { get; set; } = 1;

    /// <summary>Maximale Geschwindigkeit in MB/s, 0 = unbegrenzt.</summary>
    public int LimitRateMBps { get; set; }

    public bool DownloadSubtitles { get; set; }

    public string SubtitleLangs { get; set; } = "de,en";

    /// <summary>Jellyfin-Bibliotheksscan nach jedem fertigen Download.</summary>
    public bool ScanAfterDownload { get; set; } = true;

    /// <summary>Dateinamen bereinigen (Hauptschalter für alle Regeln unten).</summary>
    public bool CleanFilenames { get; set; } = true;

    /// <summary>Emojis und Sonderzeichen (Symbole, Pfeile, ™ ® ©) aus Titeln entfernen.</summary>
    public bool CleanEmojis { get; set; } = true;

    /// <summary>Senkrechte Striche (|) durch " - " ersetzen.</summary>
    public bool CleanPipes { get; set; } = true;

    /// <summary>Füllphrasen, die aus Titeln entfernt werden, eine pro Zeile (Groß-/Kleinschreibung egal, nur ganze Wörter).</summary>
    public string RemovePhrases { get; set; } =
        "ganzer Film\nganzen Film\nganze Folge\nkomplette Folge\nkompletter Film\n" +
        "Full Movie\nFull Episode\nFull Film\n" +
        "Official Video\nOffizielles Video\nOfficial Music Video\nOfficial Audio\n" +
        "HD\n4K";
}
