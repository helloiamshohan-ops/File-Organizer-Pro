namespace FileOrganizerPro.Core.Models;

public enum ActivityEventKind
{
    ScanPreview,
    SingleOrganize,
    BatchOrganize,
    PartialOrFailedRun,
    UndoOperation,
    BulkRename,
    DuplicateReviewStage,
    EmptyFolderCleanup,
    IntegrityCheck,
    WatchEvent,
    ScheduleEvent
}

public sealed class ActivityLogEvent
{
    public string EventId { get; set; } = Guid.NewGuid().ToString("N");

    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;

    public DateTime TimestampLocal => TimestampUtc.ToLocalTime();

    public ActivityEventKind Kind { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Summary { get; set; } = string.Empty;

    public string FolderPath { get; set; } = string.Empty;

    public int AffectedCount { get; set; }

    public int FailedCount { get; set; }

    public string? RelatedOperationId { get; set; }

    public string KindLabel => Kind switch
    {
        ActivityEventKind.ScanPreview => "Preview Scan",
        ActivityEventKind.SingleOrganize => "Organized",
        ActivityEventKind.BatchOrganize => "Batch Run",
        ActivityEventKind.PartialOrFailedRun => "Attention Needed",
        ActivityEventKind.UndoOperation => "Undo",
        ActivityEventKind.BulkRename => "Bulk Rename",
        ActivityEventKind.DuplicateReviewStage => "Duplicate Staging",
        ActivityEventKind.EmptyFolderCleanup => "Empty Folders",
        ActivityEventKind.IntegrityCheck => "Integrity Hash",
        ActivityEventKind.WatchEvent => "Watch Queue",
        ActivityEventKind.ScheduleEvent => "Scheduled Check",
        _ => "Activity"
    };
}
