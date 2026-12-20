using System.Text.Json;
using System.Text.Json.Serialization;
using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public static class DataMigrationService
{
    public const int CurrentSchemaVersion = 3;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static (AppSettings Settings, bool WasMigrated) DeserializeAndMigrateSettings(string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return (new AppSettings(), false);
        }

        using var jsonDoc = JsonDocument.Parse(rawJson);
        var root = jsonDoc.RootElement;

        var fileSchemaVersion = 1;
        if (root.TryGetProperty("schemaVersion", out var versionProp) &&
            versionProp.ValueKind == JsonValueKind.Number &&
            versionProp.TryGetInt32(out var parsedVer))
        {
            fileSchemaVersion = parsedVer;
        }

        var hasAdvancedRulesInJson =
            root.TryGetProperty("advancedRules", out var advProp) &&
            advProp.ValueKind == JsonValueKind.Array &&
            advProp.GetArrayLength() > 0;

        var loaded = JsonSerializer.Deserialize<AppSettings>(rawJson, JsonOptions) ?? new AppSettings();
        var migrated = false;

        loaded.CategoryRules ??= [];
        if (loaded.CategoryRules.Count == 0 || !RuleValidator.ValidateRules(loaded.CategoryRules).IsValid)
        {
            loaded.CategoryRules = DefaultRulesProvider.CreateDefaultRules();
        }

        if (fileSchemaVersion < CurrentSchemaVersion)
        {
            // V2 → V3: add any missing V3 default file-family categories while preserving
            // the user's existing custom categories and extensions.
            var defaultCategories = DefaultRulesProvider.CreateDefaultRules();
            foreach (var defaultCat in defaultCategories)
            {
                if (!loaded.CategoryRules.Any(c =>
                        string.Equals(c.CategoryName, defaultCat.CategoryName, StringComparison.OrdinalIgnoreCase)))
                {
                    loaded.CategoryRules.Add(defaultCat.Clone());
                    migrated = true;
                }
            }
        }

        if (fileSchemaVersion < CurrentSchemaVersion || !hasAdvancedRulesInJson)
        {
            var priority = 10;
            loaded.AdvancedRules = loaded.CategoryRules
                .Select(cat =>
                {
                    var adv = AdvancedOrganizationRule.FromCategoryRule(cat, priority);
                    priority += 10;
                    return adv;
                })
                .ToList();

            var hasProfilesInJson =
                root.TryGetProperty("profiles", out var profProp) &&
                profProp.ValueKind == JsonValueKind.Array &&
                profProp.GetArrayLength() > 0;

            var needsProfileRegeneration = !hasProfilesInJson || fileSchemaVersion < CurrentSchemaVersion;

            if (needsProfileRegeneration)
            {
                loaded.Profiles = DefaultRulesProvider.CreateDefaultProfiles();
                if (loaded.Profiles.Count > 0)
                {
                    loaded.Profiles[0].OperationMode = loaded.DefaultOperationMode;
                    loaded.Profiles[0].CollisionPolicy = loaded.DefaultCollisionPolicy;
                    loaded.Profiles[0].IncludeSubfolders = loaded.IncludeSubfoldersByDefault;
                    loaded.Profiles[0].DetectDuplicates = loaded.DetectDuplicatesByDefault;
                    loaded.Profiles[0].OrganizeUnmatchedToOther = loaded.OrganizeUnmatchedToOther;
                    loaded.Profiles[0].SkipHiddenAndSystemFiles = loaded.SkipHiddenAndSystemFiles;
                    loaded.Profiles[0].Rules = loaded.AdvancedRules.Select(r => r.Clone()).ToList();
                }
            }

            loaded.SchemaVersion = CurrentSchemaVersion;
            migrated = true;
        }

        loaded.Profiles ??= DefaultRulesProvider.CreateDefaultProfiles();
        if (loaded.Profiles.Count == 0)
        {
            loaded.Profiles = DefaultRulesProvider.CreateDefaultProfiles();
        }

        loaded.PinnedFolders = (loaded.PinnedFolders ?? [])
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Distinct(PathSafetyGuard.PathComparer)
            .ToList();

        loaded.RecentFolders = (loaded.RecentFolders ?? [])
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Distinct(PathSafetyGuard.PathComparer)
            .Take(10)
            .ToList();

        loaded.WatchConfigs ??= [];
        loaded.ScheduleConfig ??= new InAppScheduleConfig();
        loaded.ScheduleConfig.FolderPaths = (loaded.ScheduleConfig.FolderPaths ?? [])
            .Append(loaded.ScheduleConfig.FolderPath)
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Select(f => f.Trim())
            .Distinct(PathSafetyGuard.PathComparer)
            .ToList();
        loaded.ScheduleConfig.FolderPath = loaded.ScheduleConfig.FolderPaths.FirstOrDefault() ?? string.Empty;
        loaded.ScheduleConfig.IntervalMinutes = Math.Clamp(loaded.ScheduleConfig.IntervalMinutes, 1, 10080);
        loaded.ScheduleConfig.QuietHoursStartHour = Math.Clamp(loaded.ScheduleConfig.QuietHoursStartHour, 0, 23);
        loaded.ScheduleConfig.QuietHoursEndHour = Math.Clamp(loaded.ScheduleConfig.QuietHoursEndHour, 0, 23);
        loaded.ScheduleConfig.MinimumFileAgeMinutes = Math.Clamp(loaded.ScheduleConfig.MinimumFileAgeMinutes, 0, 10080);
        if (loaded.ScheduleConfig.CollisionPolicy == CollisionPolicy.Replace)
        {
            // Scheduled automation must never overwrite files unattended.
            loaded.ScheduleConfig.CollisionPolicy = CollisionPolicy.Rename;
        }

        return (loaded, migrated);
    }

    public static bool MigrateJournalDocumentInPlace(OperationJournalDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var migrated = false;
        document.Entries ??= [];
        document.ActivityEvents ??= [];

        foreach (var entry in document.Entries)
        {
            if (string.IsNullOrWhiteSpace(entry.OperationKind))
            {
                entry.OperationKind = "Organize";
                migrated = true;
            }
        }

        if (document.SchemaVersion < CurrentSchemaVersion)
        {
            var existingRelatedIds = document.ActivityEvents
                .Where(a => !string.IsNullOrEmpty(a.RelatedOperationId))
                .Select(a => a.RelatedOperationId!)
                .ToHashSet(StringComparer.Ordinal);

            foreach (var entry in document.Entries.OrderByDescending(e => e.StartedAtUtc))
            {
                if (!existingRelatedIds.Contains(entry.OperationId))
                {
                    var kind = entry.CompletionState is RunCompletionState.PartiallyCompleted or RunCompletionState.Failed
                        ? ActivityEventKind.PartialOrFailedRun
                        : ActivityEventKind.SingleOrganize;

                    document.ActivityEvents.Add(new ActivityLogEvent
                    {
                        TimestampUtc = entry.CompletedAtUtc ?? entry.StartedAtUtc,
                        Kind = kind,
                        Title = $"{entry.OperationMode} run ({entry.CompletionState})",
                        Summary = string.IsNullOrWhiteSpace(entry.SummaryMessage)
                            ? $"{entry.SucceededCount} succeeded, {entry.SkippedCount} skipped, {entry.FailedCount} failed."
                            : entry.SummaryMessage,
                        FolderPath = entry.SourceFolderPath,
                        AffectedCount = entry.SucceededCount,
                        FailedCount = entry.FailedCount,
                        RelatedOperationId = entry.OperationId
                    });
                }

                if (entry.WasUndone)
                {
                    document.ActivityEvents.Add(new ActivityLogEvent
                    {
                        TimestampUtc = entry.UndoneAtUtc ?? entry.CompletedAtUtc ?? entry.StartedAtUtc,
                        Kind = ActivityEventKind.UndoOperation,
                        Title = "Undid previous file organization",
                        Summary = entry.UndoSummary ?? "Restored moved files from V1 history.",
                        FolderPath = entry.SourceFolderPath,
                        AffectedCount = entry.ReversibleCount,
                        RelatedOperationId = entry.OperationId
                    });
                }
            }

            document.ActivityEvents = document.ActivityEvents
                .OrderByDescending(a => a.TimestampUtc)
                .Take(200)
                .ToList();

            document.SchemaVersion = CurrentSchemaVersion;
            migrated = true;
        }

        return migrated;
    }
}
