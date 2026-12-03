using System.Text;
using Xplore.Core.Settings;

namespace Xplore.Core.Logging;

// Severity of a log entry; a setting of Off writes nothing, otherwise entries of that severity and above are written.
public enum LogLevel { Debug, Info, Warning, Error, Off }

// The application log: one file per day, xplore-yyyyMMdd.log in the logs folder; files older than the retention are deleted when the log is configured.
// Entries: "yyyy-MM-dd HH:mm:ss.fff LEVEL [thread id] message", followed by the exception text if any.
public static class Log
{
    private static readonly object Gate = new();
    private static volatile LogLevel _level = LogLevel.Info;
    private static string _folder = Path.Combine(AppFolder.Location, "logs");

    public static string Folder => _folder;

    public static void Configure(LogLevel level, int retentionDays, string? folder = null)
    {
        _level = level;
        if (folder is not null)
        {
            _folder = folder;
        }

        if (level != LogLevel.Off)
        {
            Prune(retentionDays);
        }
    }

    public static void Debug(string message) => Write(LogLevel.Debug, message);

    public static void Info(string message) => Write(LogLevel.Info, message);

    public static void Warning(string message, Exception? error = null) => Write(LogLevel.Warning, message, error);

    public static void Error(string message, Exception? error = null) => Write(LogLevel.Error, message, error);

    public static void Write(LogLevel level, string message, Exception? error = null)
    {
        if (level < _level || _level == LogLevel.Off)
            return;

        var now = DateTime.Now;
        var text = new StringBuilder()
            .Append(now.ToString("yyyy-MM-dd HH:mm:ss.fff")).Append(' ')
            .Append(level.ToString().ToUpperInvariant().PadRight(7)).Append(" [")
            .Append(Environment.CurrentManagedThreadId).Append("] ")
            .AppendLine(message);
        if (error is not null)
        {
            text.AppendLine(error.ToString());
        }

        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(_folder);
                File.AppendAllText(Path.Combine(_folder, $"xplore-{now:yyyyMMdd}.log"), text.ToString());
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // logging must never break the application
        }
    }

    private static void Prune(int retentionDays)
    {
        try
        {
            if (!Directory.Exists(_folder))
                return;

            var limit = DateTime.Now.AddDays(-Math.Max(retentionDays, 1));
            Directory.EnumerateFiles(_folder, "xplore-*.log")
                .Where(f => File.GetLastWriteTime(f) < limit)
                .ToList()
                .ForEach(File.Delete);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // an undeletable old file is left for the next start
        }
    }
}
