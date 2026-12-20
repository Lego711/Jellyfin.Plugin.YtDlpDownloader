namespace Jellyfin.Plugin.YtDlpDownloader.Services;

public record LogLine(DateTime Time, string Level, string Message);

/// <summary>Kleiner Ringpuffer mit den letzten Plugin-Meldungen für den Logs-Tab.</summary>
public static class PluginLog
{
    private const int MaxLines = 1000;
    private static readonly object Gate = new();
    private static readonly Queue<LogLine> Lines = new();

    public static void Add(string level, string message)
    {
        lock (Gate)
        {
            Lines.Enqueue(new LogLine(DateTime.UtcNow, level, message));
            while (Lines.Count > MaxLines) Lines.Dequeue();
        }
    }

    public static void Info(string message) => Add("INFO", message);

    public static void Warn(string message) => Add("WARN", message);

    public static void Error(string message) => Add("ERROR", message);

    public static IReadOnlyList<LogLine> Tail(int count)
    {
        lock (Gate)
        {
            return Lines.TakeLast(Math.Clamp(count, 1, MaxLines)).ToList();
        }
    }

    public static void Clear()
    {
        lock (Gate)
        {
            Lines.Clear();
        }
    }
}
