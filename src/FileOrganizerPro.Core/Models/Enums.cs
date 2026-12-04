namespace FileOrganizerPro.Core.Models;

public enum OperationMode
{
    Move,
    Copy
}

public enum CollisionPolicy
{
    Rename,
    Skip,
    Replace
}

public enum AppTheme
{
    Light,
    Dark
}

public enum PlannedActionType
{
    Move,
    Copy,
    RenameAndMove,
    RenameAndCopy,
    ReplaceAndMove,
    ReplaceAndCopy,
    SkipCollision,
    SkipAlreadyInCategoryFolder,
    SkipUnmatchedExtension,
    SkipFilteredOut,
    SkipSymbolicLink,
    SkipHiddenOrSystem,
    SkipProtectedAppFile
}

public enum ExecutionOutcomeStatus
{
    Succeeded,
    Skipped,
    Failed,
    Cancelled
}

public enum RunCompletionState
{
    InProgress,
    Completed,
    CompletedWithSkips,
    PartiallyCompleted,
    Cancelled,
    Failed
}

public enum ScanIssueKind
{
    AccessDenied,
    PathTooLong,
    SymbolicLinkSkipped,
    FileLockedOrInaccessible,
    InvalidPath
}

public enum SizeFilterPreset
{
    AnySize,
    Under1MB,
    From1MBTo50MB,
    From50MBTo500MB,
    Over500MB
}

public enum DateFilterPreset
{
    AnyTime,
    Today,
    Last7Days,
    Last30Days,
    LastYear,
    OlderThanOneYear
}

public enum PreviewSortField
{
    FileName,
    Category,
    Extension,
    Size,
    ModifiedDate,
    SourceRelativePath,
    DestinationRelativePath,
    Action
}

public enum PreviewQuickScope
{
    AllFiles,
    WillOrganizeOnly,
    CollisionsOnly,
    DuplicatesOnly,
    SkippedOnly
}

public enum UndoCompletionState
{
    FullyUndone,
    PartiallyUndone,
    NothingUndone,
    Failed
}
