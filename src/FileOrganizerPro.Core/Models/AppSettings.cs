using FileOrganizerPro.Core.Services;

namespace FileOrganizerPro.Core.Models;

public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 3;

    public AppTheme Theme { get; set; } = AppTheme.Light;

    public OperationMode DefaultOperationMode { get; set; } = OperationMode.Move;

    public CollisionPolicy DefaultCollisionPolicy { get; set; } = CollisionPolicy.Rename;

    public bool IncludeSubfoldersByDefault { get; set; }

    public bool DetectDuplicatesByDefault { get; set; }

    public bool OrganizeUnmatchedToOther { get; set; } = true;

    public bool SkipHiddenAndSystemFiles { get; set; } = true;

    public List<string> RecentFolders { get; set; } = [];

    public List<string> PinnedFolders { get; set; } = [];

    public List<CategoryRule> CategoryRules { get; set; } = DefaultRulesProvider.CreateDefaultRules();

    public List<AdvancedOrganizationRule> AdvancedRules { get; set; } = DefaultRulesProvider.CreateDefaultAdvancedRules();

    public List<OrganizationProfile> Profiles { get; set; } = DefaultRulesProvider.CreateDefaultProfiles();

    public List<WatchFolderConfig> WatchConfigs { get; set; } = [];

    public InAppScheduleConfig ScheduleConfig { get; set; } = new();

    public bool StartWithWindows { get; set; }

    public bool StartMinimizedToTray { get; set; } = true;

    public bool MinimizeToTrayOnClose { get; set; } = true;

    public bool ShowTrayNotifications { get; set; } = true;

    public AppSettings Clone()
    {
        return new AppSettings
        {
            SchemaVersion = SchemaVersion,
            Theme = Theme,
            DefaultOperationMode = DefaultOperationMode,
            DefaultCollisionPolicy = DefaultCollisionPolicy,
            IncludeSubfoldersByDefault = IncludeSubfoldersByDefault,
            DetectDuplicatesByDefault = DetectDuplicatesByDefault,
            OrganizeUnmatchedToOther = OrganizeUnmatchedToOther,
            SkipHiddenAndSystemFiles = SkipHiddenAndSystemFiles,
            RecentFolders = [.. RecentFolders],
            PinnedFolders = [.. PinnedFolders],
            CategoryRules = CategoryRules.Select(r => r.Clone()).ToList(),
            AdvancedRules = AdvancedRules.Select(r => r.Clone()).ToList(),
            Profiles = Profiles.Select(p => p.Clone()).ToList(),
            WatchConfigs = WatchConfigs.Select(w => w.Clone()).ToList(),
            ScheduleConfig = ScheduleConfig.Clone(),
            StartWithWindows = StartWithWindows,
            StartMinimizedToTray = StartMinimizedToTray,
            MinimizeToTrayOnClose = MinimizeToTrayOnClose,
            ShowTrayNotifications = ShowTrayNotifications
        };
    }
}
