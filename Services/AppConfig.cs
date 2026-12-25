using System.Text.Json;

namespace HMS.Services;

/// <summary>
/// Central application configuration loaded from optional appsettings.json
/// and environment variables, with LocalApplicationData defaults.
/// </summary>
public sealed class AppConfig
{
    private static readonly object SyncRoot = new();
    private static AppConfig? current;

    public static string DefaultAppFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "HMS"
    );

    public string DatabasePath { get; init; } = Path.Combine(DefaultAppFolder, "hms.db");

    public string LogDirectory { get; init; } = Path.Combine(DefaultAppFolder, "logs");

    public string? InitialAdminPassword { get; init; }

    public static AppConfig Current
    {
        get
        {
            lock (SyncRoot)
            {
                current ??= Load();
                return current;
            }
        }
    }

    public static void Reload(string? configFilePath = null)
    {
        lock (SyncRoot)
        {
            current = Load(configFilePath);
        }
    }

    public static AppConfig Load(string? configFilePath = null)
    {
        string dbPath = Path.Combine(DefaultAppFolder, "hms.db");
        string logDir = Path.Combine(DefaultAppFolder, "logs");
        string? initialAdminPassword = null;

        IEnumerable<string> candidateFiles = configFilePath != null
            ? [configFilePath]
            : [
                Path.Combine(AppContext.BaseDirectory, "appsettings.json"),
                Path.Combine(DefaultAppFolder, "appsettings.json")
            ];

        foreach (string candidate in candidateFiles)
        {
            if (!File.Exists(candidate))
            {
                continue;
            }

            try
            {
                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(candidate));
                JsonElement root = doc.RootElement;

                if (root.TryGetProperty("Database", out JsonElement dbSection))
                {
                    if (dbSection.TryGetProperty("Path", out JsonElement pathElem) &&
                        pathElem.ValueKind == JsonValueKind.String &&
                        !string.IsNullOrWhiteSpace(pathElem.GetString()))
                    {
                        dbPath = ExpandPath(pathElem.GetString()!);
                    }
                }
                else if (root.TryGetProperty("DatabasePath", out JsonElement flatDb) &&
                         flatDb.ValueKind == JsonValueKind.String &&
                         !string.IsNullOrWhiteSpace(flatDb.GetString()))
                {
                    dbPath = ExpandPath(flatDb.GetString()!);
                }

                if (root.TryGetProperty("Logging", out JsonElement logSection) &&
                    logSection.TryGetProperty("Directory", out JsonElement logElem) &&
                    logElem.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(logElem.GetString()))
                {
                    logDir = ExpandPath(logElem.GetString()!);
                }

                if (root.TryGetProperty("Security", out JsonElement secSection) &&
                    secSection.TryGetProperty("InitialAdminPassword", out JsonElement pwElem) &&
                    pwElem.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(pwElem.GetString()))
                {
                    initialAdminPassword = pwElem.GetString();
                }
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                // Ignore malformed optional config so startup can fall back safely.
            }
        }

        string? envDb = Environment.GetEnvironmentVariable("HMS_DB_PATH");
        if (!string.IsNullOrWhiteSpace(envDb))
        {
            dbPath = ExpandPath(envDb);
        }

        string? envLog = Environment.GetEnvironmentVariable("HMS_LOG_DIR");
        if (!string.IsNullOrWhiteSpace(envLog))
        {
            logDir = ExpandPath(envLog);
        }

        string? envAdminPw = Environment.GetEnvironmentVariable("HMS_INITIAL_ADMIN_PASSWORD");
        if (!string.IsNullOrWhiteSpace(envAdminPw))
        {
            initialAdminPassword = envAdminPw;
        }

        return new AppConfig
        {
            DatabasePath = Path.GetFullPath(dbPath),
            LogDirectory = Path.GetFullPath(logDir),
            InitialAdminPassword = initialAdminPassword
        };
    }

    private static string ExpandPath(string rawPath)
    {
        string expanded = Environment.ExpandEnvironmentVariables(rawPath.Trim());
        return Path.IsPathRooted(expanded)
            ? expanded
            : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, expanded));
    }
}
