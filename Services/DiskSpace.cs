namespace Jellyfin.Plugin.YtDlpDownloader.Services;

public static class DiskSpace
{
    /// <summary>Freier Speicher in Bytes auf dem Datenträger, der den Pfad enthält (längster passender Mountpunkt), sonst null.</summary>
    public static long? FreeBytes(string path)
    {
        try
        {
            var full = Path.GetFullPath(path);
            DriveInfo? best = null;
            var bestLen = -1;
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    if (!d.IsReady) continue;
                    var root = d.RootDirectory.FullName;
                    var prefix = root.TrimEnd('/', '\\') + Path.DirectorySeparatorChar;
                    var matches = string.Equals(full.TrimEnd('/', '\\') + Path.DirectorySeparatorChar, prefix, StringComparison.Ordinal)
                                  || (full + Path.DirectorySeparatorChar).StartsWith(prefix, StringComparison.Ordinal);
                    if (matches && root.Length > bestLen)
                    {
                        best = d;
                        bestLen = root.Length;
                    }
                }
                catch
                {
                    // einzelne Laufwerke (z. B. Pseudo-Dateisysteme) überspringen
                }
            }

            return best?.AvailableFreeSpace;
        }
        catch
        {
            return null;
        }
    }

    public static string Format(long? bytes)
    {
        if (bytes == null) return "unbekannt";
        double b = bytes.Value;
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        var i = 0;
        while (b >= 1024 && i < units.Length - 1)
        {
            b /= 1024;
            i++;
        }

        return string.Create(System.Globalization.CultureInfo.GetCultureInfo("de-DE"), $"{b:0.#} {units[i]}");
    }
}
