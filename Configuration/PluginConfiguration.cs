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

    /// <summary>Maximale Videohöhe in Pixel, 0 = keine Begrenzung (beste verfügbare Auflösung).</summary>
    public int MaxHeight { get; set; } = 1080;

    /// <summary>"compat" = H.264/AAC innerhalb der Auflösung bevorzugen, "best" = beste Qualität (AV1/VP9 erlaubt).</summary>
    public string VideoCodec { get; set; } = "compat";

    /// <summary>Container der Videodatei: "mkv" oder "mp4".</summary>
    public string VideoContainer { get; set; } = "mkv";

    /// <summary>mp3-Qualität: "best" (VBR), "320", "256", "192" oder "128" kbit/s.</summary>
    public string AudioQuality { get; set; } = "best";

    /// <summary>Thumbnail als Cover in die mp3-Datei einbetten.</summary>
    public bool AudioEmbedCover { get; set; } = true;

    /// <summary>Cover mittig auf 1:1 zuschneiden.</summary>
    public bool AudioCoverSquare { get; set; } = true;

    public bool AllowPlaylists { get; set; }

    /// <summary>Anzahl gleichzeitiger Downloads (1-5).</summary>
    public int MaxParallel { get; set; } = 1;

    /// <summary>Maximale Geschwindigkeit in MB/s, 0 = unbegrenzt.</summary>
    public int LimitRateMBps { get; set; }

    public bool DownloadSubtitles { get; set; }

    public string SubtitleLangs { get; set; } = "de,en";

    /// <summary>"embed" = in die Videodatei einbetten, "file" = als separate .srt-Datei daneben.</summary>
    public string SubtitleMode { get; set; } = "embed";

    /// <summary>Auch automatisch erzeugte Untertitel laden.</summary>
    public bool SubtitleAuto { get; set; }

    /// <summary>Jellyfin-Bibliotheksscan nach jedem fertigen Download.</summary>
    public bool ScanAfterDownload { get; set; } = true;

    /// <summary>Bei einem Fehler in der Nachbearbeitung (ffmpeg) einmal ohne Extras (Metadaten, Thumbnail, Untertitel) neu versuchen.</summary>
    public bool RetryWithoutPostprocessing { get; set; } = true;

    /// <summary>Downloads nur starten, wenn im Zielordner mindestens so viel Speicher frei ist (in MB, 0 = nicht prüfen).</summary>
    public int MinFreeSpaceMB { get; set; } = 1024;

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
