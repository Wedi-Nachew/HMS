using System.Globalization;
using System.Text.Json;

namespace HMS.Services;

/// <summary>
/// Structured JSON-lines file logger and crash reporter.
/// </summary>
public static class AppLogger
{
    private static readonly object SyncRoot = new();
    private static string? overrideDirectory;

    public static string LogDirectory =>
        overrideDirectory ?? AppConfig.Current.LogDirectory;

    public static string CurrentLogFile => Path.Combine(
        LogDirectory,
        $"hms-{DateTime.UtcNow:yyyyMMdd}.log"
    );

    public static void UseLogDirectory(string? directory)
    {
        lock (SyncRoot)
        {
            overrideDirectory = string.IsNullOrWhiteSpace(directory)
                ? null
                : Path.GetFullPath(directory);
        }
    }

    public static void Info(string category, string message, object? data = null)
        => Write("INFO", category, message, null, data);

    public static void Warning(string category, string message, object? data = null)
        => Write("WARN", category, message, null, data);

    public static void Error(string category, string message, Exception? exception = null, object? data = null)
        => Write("ERROR", category, message, exception, data);

    public static void Fatal(string category, string message, Exception? exception = null, object? data = null)
        => Write("FATAL", category, message, exception, data);

    private static void Write(
        string level,
        string category,
        string message,
        Exception? exception,
        object? data)
    {
        try
        {
            lock (SyncRoot)
            {
                string dir = LogDirectory;
                Directory.CreateDirectory(dir);

                var entry = new
                {
                    timestampUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                    level,
                    category,
                    user = AppSession.Current?.Username ?? "anonymous",
                    role = AppSession.Current?.Role ?? string.Empty,
                    message,
                    exception = exception == null
                        ? null
                        : new
                        {
                            type = exception.GetType().FullName,
                            message = exception.Message,
                            stackTrace = exception.StackTrace
                        },
                    data
                };

                string line = JsonSerializer.Serialize(entry);
                File.AppendAllText(CurrentLogFile, line + Environment.NewLine);
            }
        }
        catch
        {
            // Logging must never crash the application.
        }
    }
}
