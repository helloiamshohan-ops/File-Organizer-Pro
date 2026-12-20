using System.Text.Json.Serialization;
using FileOrganizerPro.Core.Services;

namespace FileOrganizerPro.Core.Models;

public enum ScheduleActionMode
{
    QueueForReviewOnly,
    RunSafeNonOverwritingProfile
}

public sealed class WatchFolderConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string FolderPath { get; set; } = string.Empty;

    public List<string> FolderPaths { get; set; } = [];

    public string ProfileId { get; set; } = string.Empty;

    public string ProfileName { get; set; } = "Default Profile";

    public bool IsActive { get; set; }

    public bool AutoOrganizeOptIn { get; set; }

    [JsonIgnore]
    public string BehaviorSummary => AutoOrganizeOptIn
        ? "Auto-organize opt-in (Rename/Skip only — never overwrites)"
        : "Review queue only (no files moved automatically)";

    public WatchFolderConfig Clone()
    {
        return new WatchFolderConfig
        {
            Id = Id,
            FolderPath = FolderPath,
            FolderPaths = [.. FolderPaths],
            ProfileId = ProfileId,
            ProfileName = ProfileName,
            IsActive = IsActive,
            AutoOrganizeOptIn = AutoOrganizeOptIn
        };
    }
}

public sealed record WatchedFileQueueItem
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    public DateTime DetectedAtUtc { get; init; } = DateTime.UtcNow;

    public DateTime DetectedAtLocal => DetectedAtUtc.ToLocalTime();

    public string WatchedFolderPath { get; init; } = string.Empty;

    public string FullFilePath { get; init; } = string.Empty;

    public string FileName { get; init; } = string.Empty;

    public long SizeBytes { get; init; }

    public string FormattedSize => PathSafetyGuard.FormatBytes(SizeBytes);

    public string PlannedCategory { get; init; } = string.Empty;

    public string PlannedRuleExplanation { get; init; } = string.Empty;

    public bool WasAutoOrganized { get; init; }

    public string StatusNote { get; init; } = "Queued for your review — file has not been moved.";
}

public sealed class InAppScheduleConfig
{
    public bool IsEnabled { get; set; }

    public string FolderPath { get; set; } = string.Empty;

    public List<string> FolderPaths { get; set; } = [];

    public string ProfileId { get; set; } = string.Empty;

    public int IntervalMinutes { get; set; } = 60;

    public ScheduleActionMode ActionMode { get; set; } = ScheduleActionMode.QueueForReviewOnly;

    public bool UseQuietHours { get; set; } = true;

    public int QuietHoursStartHour { get; set; } = 22;

    public int QuietHoursEndHour { get; set; } = 7;

    public DateTime? LastRunUtc { get; set; }

    public CollisionPolicy CollisionPolicy { get; set; } = CollisionPolicy.Rename;

    public bool IncludeSubfolders { get; set; }

    public bool OrganizeUnmatchedToOther { get; set; } = true;

    public bool SkipHiddenAndSystemFiles { get; set; } = true;

    public int MinimumFileAgeMinutes { get; set; } = 2;

    public bool RunOnStartup { get; set; } = true;

    public bool NotifyOnCompletion { get; set; } = true;

    [JsonIgnore]
    public IReadOnlyList<string> EffectiveFolderPaths =>
        FolderPaths
            .Append(FolderPath)
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Select(f => f.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public InAppScheduleConfig Clone()
    {
        return new InAppScheduleConfig
        {
            IsEnabled = IsEnabled,
            FolderPath = FolderPath,
            FolderPaths = [.. FolderPaths],
            ProfileId = ProfileId,
            IntervalMinutes = IntervalMinutes,
            ActionMode = ActionMode,
            UseQuietHours = UseQuietHours,
            QuietHoursStartHour = QuietHoursStartHour,
            QuietHoursEndHour = QuietHoursEndHour,
            LastRunUtc = LastRunUtc,
            CollisionPolicy = CollisionPolicy,
            IncludeSubfolders = IncludeSubfolders,
            OrganizeUnmatchedToOther = OrganizeUnmatchedToOther,
            SkipHiddenAndSystemFiles = SkipHiddenAndSystemFiles,
            MinimumFileAgeMinutes = MinimumFileAgeMinutes,
            RunOnStartup = RunOnStartup,
            NotifyOnCompletion = NotifyOnCompletion
        };
    }
}
