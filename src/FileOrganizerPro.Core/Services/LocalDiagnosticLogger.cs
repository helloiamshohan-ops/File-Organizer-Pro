using System.Globalization;
using System.Text;

namespace FileOrganizerPro.Core.Services;

public sealed class LocalDiagnosticLogger
{
    private readonly string _logsDirectory;
    private readonly Lock _syncLock = new();

    public LocalDiagnosticLogger(string? appDataDirectory = null)
    {
        var baseDir = PathSafetyGuard.NormalizeDirectoryPath(
            appDataDirectory ?? PathSafetyGuard.GetDefaultAppDataDirectory());
        _logsDirectory = Path.Combine(baseDir, "Logs");
    }

    public string LogsDirectory => _logsDirectory;

    public string CurrentLogFilePath =>
        Path.Combine(_logsDirectory, $"app-{DateTime.UtcNow.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.log");

    public void LogInfo(string message) => WriteLine("INFO", message);

    public void LogWarning(string message) => WriteLine("WARN", message);

    public void LogError(string message) => WriteLine("ERROR", message);

    private void WriteLine(string level, string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        try
        {
            lock (_syncLock)
            {
                Directory.CreateDirectory(_logsDirectory);
                var timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture);
                var singleLine = message.Replace('\r', ' ').Replace('\n', ' ');
                var line = $"[{timestamp}] [{level}] {singleLine}{Environment.NewLine}";
                File.AppendAllText(CurrentLogFilePath, line, Encoding.UTF8);
            }
        }
        catch
        {
            // Logging is purely diagnostic and must never disrupt user operations.
        }
    }
}
