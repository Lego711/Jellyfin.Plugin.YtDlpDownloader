using System.Globalization;
using System.Text.RegularExpressions;
using Jellyfin.Plugin.YtDlpDownloader.Configuration;

namespace Jellyfin.Plugin.YtDlpDownloader.Services;

/// <summary>Baut die yt-dlp-Optionen für Format, Qualität, Cover und Untertitel aus der Konfiguration.</summary>
public static class MediaArgs
{
    private static readonly Regex SafeLangs = new(@"^[A-Za-z0-9,.*_-]+$", RegexOptions.Compiled);

    /// <summary>Schneidet das Cover beim Einbetten mittig auf 1:1 zu (die Bildkopie wird dabei neu als JPEG kodiert).</summary>
    private const string CoverSquare = "EmbedThumbnail+ffmpeg_o:-c:v mjpeg -q:v 2 -vf \"crop='min(iw,ih)':'min(iw,ih)'\"";

    public static string Container(PluginConfiguration cfg) =>
        string.Equals(cfg.VideoContainer, "mp4", StringComparison.OrdinalIgnoreCase) ? "mp4" : "mkv";

    public static string AudioQualityArg(string? quality) => quality switch
    {
        "320" => "320K",
        "256" => "256K",
        "192" => "192K",
        "128" => "128K",
        _ => "0" // beste VBR-Qualität
    };

    public static string SubtitleLangs(PluginConfiguration cfg) =>
        SafeLangs.IsMatch(cfg.SubtitleLangs ?? string.Empty) ? cfg.SubtitleLangs! : "de,en";

    /// <summary>Format-Auswahl für Video, z. B. bv*[height&lt;=?1080]+ba/b[height&lt;=?1080]/b (0 = keine Begrenzung).</summary>
    public static string VideoFormat(int maxHeight)
    {
        var h = Math.Clamp(maxHeight, 0, 4320);
        var filter = h > 0 ? string.Create(CultureInfo.InvariantCulture, $"[height<=?{h}]") : string.Empty;
        return $"bv*{filter}+ba/b{filter}/b";
    }

    /// <summary>Nur das Nötigste (Download und Zusammenfügen), ohne Metadaten, Thumbnail, Cover, Untertitel und Remux.</summary>
    public static void AddMinimal(IList<string> a, PluginConfiguration cfg, string mode)
    {
        if (mode == "audio")
        {
            a.Add("-x");
            a.Add("--audio-format");
            a.Add("mp3");
            a.Add("--audio-quality");
            a.Add(AudioQualityArg(cfg.AudioQuality));
            return;
        }

        a.Add("-f");
        a.Add(VideoFormat(cfg.MaxHeight));
        if (!string.Equals(cfg.VideoCodec, "best", StringComparison.OrdinalIgnoreCase))
        {
            a.Add("-S");
            a.Add("res,vcodec:h264,acodec:aac");
        }

        a.Add("--merge-output-format");
        a.Add(Container(cfg));
    }

    public static void Add(IList<string> a, PluginConfiguration cfg, string mode)
    {
        a.Add("--embed-metadata");

        if (mode == "audio")
        {
            a.Add("-x");
            a.Add("--audio-format");
            a.Add("mp3");
            a.Add("--audio-quality");
            a.Add(AudioQualityArg(cfg.AudioQuality));

            if (cfg.AudioEmbedCover)
            {
                a.Add("--embed-thumbnail");
                a.Add("--convert-thumbnails");
                a.Add("jpg");
                if (cfg.AudioCoverSquare)
                {
                    a.Add("--postprocessor-args");
                    a.Add(CoverSquare);
                }
            }

            return;
        }

        // Video: Thumbnail als Poster neben die Datei legen
        a.Add("--write-thumbnail");
        a.Add("--convert-thumbnails");
        a.Add("jpg");

        a.Add("-f");
        a.Add(VideoFormat(cfg.MaxHeight));

        // Innerhalb der gewählten Auflösung bevorzugt H.264/AAC (spielt ohne Umwandlung auf den meisten Geräten)
        if (!string.Equals(cfg.VideoCodec, "best", StringComparison.OrdinalIgnoreCase))
        {
            a.Add("-S");
            a.Add("res,vcodec:h264,acodec:aac");
        }

        var container = Container(cfg);
        a.Add("--merge-output-format");
        a.Add(container);
        a.Add("--remux-video");
        a.Add(container);

        if (cfg.DownloadSubtitles)
        {
            a.Add("--sub-langs");
            a.Add(SubtitleLangs(cfg));
            if (cfg.SubtitleAuto) a.Add("--write-auto-subs");

            if (string.Equals(cfg.SubtitleMode, "file", StringComparison.OrdinalIgnoreCase))
            {
                // Separate .srt-Datei neben dem Video (z. B. "Titel.de.srt"), die Jellyfin automatisch findet
                a.Add("--write-subs");
                a.Add("--convert-subs");
                a.Add("srt");
            }
            else
            {
                // Einbetten; --embed-subs lädt die Untertitel selbst und löscht die Einzeldateien danach
                a.Add("--embed-subs");
            }
        }
    }
}
