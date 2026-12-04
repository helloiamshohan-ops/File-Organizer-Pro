using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public sealed class SettingsService
{
    private const int MaxRecentFolders = 8;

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
                await using var stream = new FileStream(
                    _settingsFilePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read);

                var loaded = await JsonSerializer.DeserializeAsync<AppSettings>(
                    stream,
                    JsonOptions,
                    cancellationToken).ConfigureAwait(false);

                if (loaded is null)
                {
                    return new AppSettings();
                }

                if (loaded.CategoryRules is null ||
                    loaded.CategoryRules.Count == 0 ||
                    !RuleValidator.ValidateRules(loaded.CategoryRules).IsValid)
                {
                    loaded.CategoryRules = DefaultRulesProvider.CreateDefaultRules();
                }

                loaded.RecentFolders = (loaded.RecentFolders ?? [])
                    .Where(f => !string.IsNullOrWhiteSpace(f))
                    .Distinct(PathSafetyGuard.PathComparer)
                    .Take(MaxRecentFolders)
                    .ToList();

                return loaded;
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

        var validation = RuleValidator.ValidateRules(settings.CategoryRules);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException(string.Join(" ", validation.Errors));
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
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
}
