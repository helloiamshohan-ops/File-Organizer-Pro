using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public sealed class SettingsService
{
    private const int MaxRecentFolders = 10;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _appDataDirectory;
    private readonly string _settingsFilePath;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public SettingsService(string? appDataDirectory = null)
    {
        _appDataDirectory = PathSafetyGuard.NormalizeDirectoryPath(
            appDataDirectory ?? PathSafetyGuard.GetDefaultAppDataDirectory());
        _settingsFilePath = Path.Combine(_appDataDirectory, "settings.json");
    }

    public string AppDataDirectory => _appDataDirectory;

    public string SettingsFilePath => _settingsFilePath;

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!File.Exists(_settingsFilePath))
            {
                return new AppSettings();
            }

            try
            {
                var rawJson = await File.ReadAllTextAsync(_settingsFilePath, Encoding.UTF8, cancellationToken)
                    .ConfigureAwait(false);

                var (settings, wasMigrated) = DataMigrationService.DeserializeAndMigrateSettings(rawJson);
                if (wasMigrated)
                {
                    await WriteInternalAsync(settings, cancellationToken).ConfigureAwait(false);
                }

                return settings;
            }
            catch
            {
                return new AppSettings();
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (settings.AdvancedRules is { Count: > 0 })
        {
            var conflictErrors = RuleConflictAnalyzer.Analyze(settings.AdvancedRules)
                .Where(w => w.Severity == RuleConflictSeverity.Error)
                .Select(w => w.Issue)
                .ToList();

            if (conflictErrors.Count > 0)
            {
                throw new InvalidOperationException(string.Join(" ", conflictErrors));
            }
        }
        else
        {
            var validation = RuleValidator.ValidateRules(settings.CategoryRules);
            if (!validation.IsValid)
            {
                throw new InvalidOperationException(string.Join(" ", validation.Errors));
            }
        }

        settings.SchemaVersion = DataMigrationService.CurrentSchemaVersion;

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await WriteInternalAsync(settings, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public static void RecordRecentFolder(AppSettings settings, string folderPath)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            return;
        }

        var normalized = PathSafetyGuard.NormalizeDirectoryPath(folderPath);
        settings.RecentFolders.RemoveAll(
            existing => string.Equals(existing, normalized, PathSafetyGuard.PathComparison));
        settings.RecentFolders.Insert(0, normalized);

        if (settings.RecentFolders.Count > MaxRecentFolders)
        {
            settings.RecentFolders.RemoveRange(MaxRecentFolders, settings.RecentFolders.Count - MaxRecentFolders);
        }
    }

    public static bool TogglePinnedFolder(AppSettings settings, string folderPath)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            return false;
        }

        var normalized = PathSafetyGuard.NormalizeDirectoryPath(folderPath);
        var removed = settings.PinnedFolders.RemoveAll(
            existing => string.Equals(existing, normalized, PathSafetyGuard.PathComparison));

        if (removed > 0)
        {
            return false;
        }

        settings.PinnedFolders.Insert(0, normalized);
        return true;
    }

    private async Task WriteInternalAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_appDataDirectory);
        var tempPath = Path.Combine(_appDataDirectory, $"settings.json.{Guid.NewGuid():N}.tmp");

        try
        {
            var json = JsonSerializer.Serialize(settings, JsonOptions);
            await File.WriteAllTextAsync(tempPath, json, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
            File.Move(tempPath, _settingsFilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch
                {
                    // Best-effort cleanup.
                }
            }
        }
    }
}
