namespace Jellyfin.Plugin.YtDlpDownloader.Services;

public record MediaTypeDef(string Name, string Folder, string Template);

public static class MediaTypes
{
    /// <summary>Zeilenformat: Name|Ordner|Template (Template optional).</summary>
    public static IReadOnlyList<MediaTypeDef> Parse(string? text)
    {
        var list = new List<MediaTypeDef>();
        foreach (var raw in (text ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = raw.Trim().Split('|');
            if (p.Length < 2 || string.IsNullOrWhiteSpace(p[0])) continue;
            var template = p.Length > 2 ? p[2].Trim() : string.Empty;
            list.Add(new MediaTypeDef(p[0].Trim(), p[1].Trim(), template));
        }

        return list;
    }

    /// <summary>Macht aus Benutzereingaben einen sicheren relativen Pfad (kein "..", keine Laufwerks-/Root-Pfade).</summary>
    public static string SafeRelative(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var invalid = Path.GetInvalidFileNameChars();
        var parts = input.Replace('\\', '/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => new string(s.Trim().Select(c => invalid.Contains(c) ? '_' : c).ToArray()))
            .Where(s => s.Length > 0 && s != "." && s != "..");
        return string.Join('/', parts);
    }
}
