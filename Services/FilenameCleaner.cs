using System.Text.RegularExpressions;
using Jellyfin.Plugin.YtDlpDownloader.Configuration;

namespace Jellyfin.Plugin.YtDlpDownloader.Services;

/// <summary>Eine Bereinigungsregel in der Schreibweise von Python (yt-dlp) und .NET (Vorschau).</summary>
public record CleanRule(string Python, string Net, string Replacement, bool IgnoreCase);

/// <summary>
/// Bereinigt Titel für Dateinamen: Füllphrasen, Emojis, senkrechte Striche und doppelte Trennzeichen.
/// yt-dlp wendet die Regeln mit --replace-in-metadata an; die Vorschau nutzt dieselben Regeln mit .NET.
/// </summary>
public static class FilenameCleaner
{
    /// <summary>Felder, auf die die Regeln angewendet werden (kommagetrennt, wie yt-dlp es erwartet).</summary>
    public const string Fields = "title,uploader,channel";

    private const int MaxPhrases = 100;
    private const int MaxPhraseLength = 100;

    public static IReadOnlyList<string> Phrases(string? text) =>
        (text ?? string.Empty)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(p => p.Length > 0 && p.Length <= MaxPhraseLength)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxPhrases)
            .ToList();

    public static IReadOnlyList<CleanRule> Rules(PluginConfiguration cfg)
    {
        var rules = new List<CleanRule>();
        if (!cfg.CleanFilenames) return rules;

        // 1. Füllphrasen (nur als ganze Wörter, Groß-/Kleinschreibung egal)
        foreach (var phrase in Phrases(cfg.RemovePhrases))
        {
            var esc = Regex.Escape(phrase);
            rules.Add(new CleanRule($@"(?i)(?<!\w)(?:{esc})(?!\w)", $@"(?<!\w)(?:{esc})(?!\w)", string.Empty, true));
        }

        // 2. Emojis und Symbole
        if (cfg.CleanEmojis)
        {
            rules.Add(new CleanRule(
                @"[\U0001F000-\U0001FAFF\u2190-\u21FF\u2300-\u23FF\u25A0-\u25FF\u2600-\u27BF\u2B00-\u2BFF\u2122\u00AE\u00A9\uFE0E\uFE0F\u200D\u20E3]",
                @"[\uD83C-\uD83E][\uDC00-\uDFFF]|[\u2190-\u21FF\u2300-\u23FF\u25A0-\u25FF\u2600-\u27BF\u2B00-\u2BFF\u2122\u00AE\u00A9\uFE0E\uFE0F\u200D\u20E3]",
                string.Empty,
                false));
        }

        // 3. Senkrechte Striche (auch die Varianten | ∣ ｜ ¦) durch " - " ersetzen
        if (cfg.CleanPipes)
        {
            const string pipe = @"\s*[|\u2223\uFF5C\u00A6]\s*";
            rules.Add(new CleanRule(pipe, pipe, " - ", false));
        }

        // 4. Leere Klammern, die nach dem Entfernen übrig bleiben
        const string brackets = @"[\(\[\{]\s*[\)\]\}]";
        rules.Add(new CleanRule(brackets, brackets, string.Empty, false));

        // 5. Mehrfache Trennstriche
        const string dup = @"(?:\s*[-–—]\s*){2,}";
        rules.Add(new CleanRule(dup, dup, " - ", false));

        // 6. Mehrfache Leerzeichen
        const string ws = @"\s{2,}";
        rules.Add(new CleanRule(ws, ws, " ", false));

        // 7. Trennzeichen und Leerraum am Anfang und Ende
        const string trim = @"^[\s\-–—:,;|/]+|[\s\-–—:,;|/]+$";
        rules.Add(new CleanRule(trim, trim, string.Empty, false));

        return rules;
    }

    /// <summary>Wendet die Regeln mit .NET an (für die Vorschau und Tests).</summary>
    public static string Clean(string input, PluginConfiguration cfg)
    {
        var s = input ?? string.Empty;
        foreach (var r in Rules(cfg))
        {
            s = Regex.Replace(s, r.Net, r.Replacement, r.IgnoreCase ? RegexOptions.IgnoreCase : RegexOptions.None);
        }

        return s;
    }

    /// <summary>Hängt die Regeln als yt-dlp-Optionen an.</summary>
    public static void AddYtDlpArgs(IList<string> args, PluginConfiguration cfg)
    {
        foreach (var r in Rules(cfg))
        {
            args.Add("--replace-in-metadata");
            args.Add(Fields);
            args.Add(r.Python);
            args.Add(r.Replacement);
        }
    }
}
