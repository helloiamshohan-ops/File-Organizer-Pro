using System.Text.Json.Serialization;

namespace FileOrganizerPro.Core.Models;

public sealed class ExecutionRequest
{
    public required OrganizationPlan Plan { get; init; }

    public bool ExplicitReplaceConfirmationGranted { get; init; }
}

public sealed record ExecutionProgress(
    int ProcessedCount,
    int TotalCount,
    int SucceededCount,
    int SkippedCount,
    int FailedCount,
    string CurrentActivity,
    string? CurrentFilePath = null)
{
    public double PercentComplete =>
        TotalCount <= 0
            ? 100.0
            : Math.Clamp((double)ProcessedCount / TotalCount * 100.0, 0.0, 100.0);
}

public sealed class FileOperationRecord
{
    public string FileName { get; set; } = string.Empty;

    public string CategoryName { get; set; } = string.Empty;

    public OperationMode OperationMode { get; set; }

    public PlannedActionType PlannedAction { get; set; }

    public string SourcePath { get; set; } = string.Empty;

    public string DestinationPath { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    public long LastModifiedUtcTicks { get; set; }

    public ExecutionOutcomeStatus Outcome { get; set; }

    public string StatusMessage { get; set; } = string.Empty;

    public string? ErrorCode { get; set; }

    public string? RecoveryGuidance { get; set; }

    public DateTime ExecutedAtUtc { get; set; } = DateTime.UtcNow;

    public bool OverwroteExistingFile { get; set; }

    public bool IsReversible { get; set; }

    public string? IrreversibleReason { get; set; }
}

public sealed class OperationJournalEntry
{
    public string OperationId { get; set; } = Guid.NewGuid().ToString("N");

    public string OperationKind { get; set; } = "Organize";

    public string? ProfileName { get; set; }

    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? CompletedAtUtc { get; set; }

    public string SourceFolderPath { get; set; } = string.Empty;

    public string? DestinationRootPath { get; set; }

    public OperationMode OperationMode { get; set; }

    public CollisionPolicy CollisionPolicy { get; set; }

    public bool IncludeSubfolders { get; set; }

    public RunCompletionState CompletionState { get; set; } = RunCompletionState.InProgress;

    public string SummaryMessage { get; set; } = string.Empty;

    public List<string> CreatedDirectories { get; set; } = [];

    public List<FileOperationRecord> Records { get; set; } = [];

    public bool WasUndone { get; set; }

    public DateTime? UndoneAtUtc { get; set; }

    public string? UndoSummary { get; set; }

    [JsonIgnore]
    public int TotalRecordsCount => Records.Count;

    [JsonIgnore]
    public int SucceededCount => Records.Count(r => r.Outcome == ExecutionOutcomeStatus.Succeeded);

    [JsonIgnore]
    public int SkippedCount => Records.Count(r => r.Outcome == ExecutionOutcomeStatus.Skipped);

    [JsonIgnore]
    public int FailedCount => Records.Count(r => r.Outcome == ExecutionOutcomeStatus.Failed);

    [JsonIgnore]
    public int CancelledCount => Records.Count(r => r.Outcome == ExecutionOutcomeStatus.Cancelled);

    [JsonIgnore]
    public int ReversibleCount => Records.Count(r => r.Outcome == ExecutionOutcomeStatus.Succeeded && r.IsReversible);

    [JsonIgnore]
    public int NonReversibleSucceededCount => Records.Count(r => r.Outcome == ExecutionOutcomeStatus.Succeeded && !r.IsReversible);
}

public sealed class OperationJournalDocument
{
    public int SchemaVersion { get; set; } = 2;

    public List<OperationJournalEntry> Entries { get; set; } = [];

    public List<ActivityLogEvent> ActivityEvents { get; set; } = [];
}

public sealed class UndoEligibility
{
    public bool CanUndo { get; init; }

    public string? OperationId { get; init; }

    public string? SourceFolderPath { get; init; }

    public DateTime? ExecutedAtUtc { get; init; }

    public int ReversibleCount { get; init; }

    public int NonReversibleCount { get; init; }

    public string Reason { get; init; } = string.Empty;

    public string? PartialUndoWarning { get; init; }
}

public sealed record UndoItemOutcome(
    string FileName,
    string OriginalSourcePath,
    string OrganizedDestinationPath,
    bool Restored,
    string Message);

public sealed class UndoResult
{
    public string OperationId { get; init; } = string.Empty;

    public UndoCompletionState State { get; init; }

    public int RestoredCount { get; init; }

    public int UnrestoredCount { get; init; }

    public int RemovedEmptyDirectoriesCount { get; init; }

    public string SummaryMessage { get; init; } = string.Empty;

    public IReadOnlyList<UndoItemOutcome> ItemOutcomes { get; init; } = [];
}
