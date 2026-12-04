using FileOrganizerPro.Core.Services;

namespace FileOrganizerPro.Core.Models;

public sealed class FilePreviewItem
{
    public string FileName { get; init; } = string.Empty;

    public string Extension { get; init; } = string.Empty;

    public string SourceFullPath { get; init; } = string.Empty;

    public string SourceRelativePath { get; init; } = string.Empty;

    public string CategoryName { get; init; } = string.Empty;

    public string BadgeKey { get; init; } = "Other";

    public string DestinationFolderName { get; init; } = string.Empty;

    public string DestinationFolderFullPath { get; init; } = string.Empty;

    public string PlannedDestinationFullPath { get; init; } = string.Empty;

    public string PlannedDestinationRelativePath { get; init; } = string.Empty;

    public long SizeBytes { get; init; }

    public string FormattedSize => PathSafetyGuard.FormatBytes(SizeBytes);

    public DateTime LastModifiedUtc { get; init; }

    public DateTime LastModifiedLocal => LastModifiedUtc.ToLocalTime();

    public PlannedActionType PlannedAction { get; init; }

    public bool HasCollision { get; init; }

    public string? Sha256Hash { get; set; }

    public bool IsExactDuplicate { get; set; }

    public int DuplicateGroupId { get; set; }

    public int DuplicateCountInGroup { get; set; }

    public string? DuplicatePrimaryRelativePath { get; set; }

    public string? MatchedRuleId { get; init; }

    public string MatchedRuleName { get; init; } = string.Empty;

    public string RuleExplanation { get; init; } = string.Empty;

    public string StatusExplanation { get; init; } = string.Empty;

    public bool WillChangeDisk =>
        PlannedAction is PlannedActionType.Move
            or PlannedActionType.Copy
            or PlannedActionType.RenameAndMove
            or PlannedActionType.RenameAndCopy
            or PlannedActionType.ReplaceAndMove
            or PlannedActionType.ReplaceAndCopy;

    public bool IsReplaceAction =>
        PlannedAction is PlannedActionType.ReplaceAndMove
            or PlannedActionType.ReplaceAndCopy;

    public string ActionDisplayLabel => PlannedAction switch
    {
        PlannedActionType.Move => "Move",
        PlannedActionType.Copy => "Copy",
        PlannedActionType.RenameAndMove => "Rename & move",
        PlannedActionType.RenameAndCopy => "Rename & copy",
        PlannedActionType.ReplaceAndMove => "Replace & move",
        PlannedActionType.ReplaceAndCopy => "Replace & copy",
        PlannedActionType.SkipCollision => "Skip (name exists)",
        PlannedActionType.SkipAlreadyInCategoryFolder => "Skip (already organized)",
        PlannedActionType.SkipUnmatchedExtension => "Skip (no matching rule)",
        PlannedActionType.SkipFilteredOut => "Skip (outside profile filter)",
        PlannedActionType.SkipSymbolicLink => "Skip (shortcut/link)",
        PlannedActionType.SkipHiddenOrSystem => "Skip (hidden/system)",
        PlannedActionType.SkipProtectedAppFile => "Skip (protected app file)",
        _ => "Skip"
    };
}

public sealed record ScanIssue(
    string Path,
    string RelativePath,
    ScanIssueKind Kind,
    string Message,
    string RecoveryGuidance);

public sealed record CategorySummaryItem(
    string CategoryName,
    string BadgeKey,
    string DestinationFolderName,
    int FileCount,
    long TotalBytes)
{
    public string FormattedSize => PathSafetyGuard.FormatBytes(TotalBytes);
}

public sealed class OrganizationPlan
{
    public string PlanId { get; init; } = Guid.NewGuid().ToString("N");

    public DateTime CreatedAtUtc { get; init; } = DateTime.UtcNow;

    public string SourceFolderPath { get; init; } = string.Empty;

    public string DestinationRootPath { get; init; } = string.Empty;

    public ScanOptions Options { get; init; } = new();

    public IReadOnlyList<FilePreviewItem> Items { get; init; } = [];

    public IReadOnlyList<ScanIssue> ScanIssues { get; init; } = [];

    public IReadOnlyList<CategorySummaryItem> CategoryBreakdown { get; init; } = [];

    public int ExcludedDestinationFoldersCount { get; init; }

    public int TotalScannedCount => Items.Count;

    public int ActionableCount => Items.Count(i => i.WillChangeDisk);

    public int SkippedCount => Items.Count(i => !i.WillChangeDisk);

    public int CollisionCount => Items.Count(i => i.HasCollision);

    public int ReplaceCount => Items.Count(i => i.IsReplaceAction);

    public int DuplicateFileCount => Items.Count(i => i.IsExactDuplicate);

    public int DuplicateGroupCount =>
        Items.Where(i => i.IsExactDuplicate && i.DuplicateGroupId > 0)
            .Select(i => i.DuplicateGroupId)
            .Distinct()
            .Count();

    public long TotalActionableBytes =>
        Items.Where(i => i.WillChangeDisk).Sum(i => i.SizeBytes);

    public string FormattedActionableBytes => PathSafetyGuard.FormatBytes(TotalActionableBytes);

    public bool HasIssues => ScanIssues.Count > 0;

    public bool RequiresExplicitReplaceConfirmation =>
        Options.CollisionPolicy == CollisionPolicy.Replace &&
        (ReplaceCount > 0 || ActionableCount > 0);
}
