using FileOrganizerPro.Core.Services;

namespace FileOrganizerPro.Core.Models;

public enum BulkRenameCaseMode
{
    Preserve,
    Lowercase,
    Uppercase,
    TitleCase
}

public enum BulkRenameNumberingMode
{
    None,
    TwoDigits,
    ThreeDigits
}

public sealed class BulkRenameOptions
{
    public string FolderPath { get; init; } = string.Empty;

    public string Prefix { get; init; } = string.Empty;

    public string Suffix { get; init; } = string.Empty;

    public string FindText { get; init; } = string.Empty;

    public string ReplaceText { get; init; } = string.Empty;

    public BulkRenameCaseMode CaseMode { get; init; } = BulkRenameCaseMode.Preserve;

    public BulkRenameNumberingMode NumberingMode { get; init; } = BulkRenameNumberingMode.None;

    public int StartNumber { get; init; } = 1;

    public string? ExtensionFilter { get; init; }

    public bool IncludeSubfolders { get; init; }

    public string? ProtectedAppDataPath { get; init; }
}

public sealed class BulkRenamePreviewItem
{
    public string SourceFullPath { get; init; } = string.Empty;

    public string SourceRelativePath { get; init; } = string.Empty;

    public string OriginalFileName { get; init; } = string.Empty;

    public string ProposedFileName { get; init; } = string.Empty;

    public string ProposedFullPath { get; init; } = string.Empty;

    public long SizeBytes { get; init; }

    public DateTime LastModifiedUtc { get; init; }

    public bool WillRename { get; init; }

    public bool HasCollisionOrError { get; init; }

    public string ValidationMessage { get; init; } = string.Empty;
}

public sealed class BulkRenamePlan
{
    public string FolderPath { get; init; } = string.Empty;

    public BulkRenameOptions Options { get; init; } = new();

    public IReadOnlyList<BulkRenamePreviewItem> Items { get; init; } = [];

    public int RenameCount => Items.Count(i => i.WillRename && !i.HasCollisionOrError);

    public int UnchangedCount => Items.Count(i => !i.WillRename && !i.HasCollisionOrError);

    public int ConflictCount => Items.Count(i => i.HasCollisionOrError);

    public bool CanExecute => RenameCount > 0 && ConflictCount == 0;
}

public sealed class LargeFileItem
{
    public string FileName { get; init; } = string.Empty;

    public string Extension { get; init; } = string.Empty;

    public string FullPath { get; init; } = string.Empty;

    public string RelativePath { get; init; } = string.Empty;

    public string DirectoryPath { get; init; } = string.Empty;

    public long SizeBytes { get; init; }

    public string FormattedSize => PathSafetyGuard.FormatBytes(SizeBytes);

    public DateTime LastModifiedUtc { get; init; }

    public DateTime LastModifiedLocal => LastModifiedUtc.ToLocalTime();
}

public sealed class DuplicateFileEntry
{
    public int GroupId { get; init; }

    public string FileName { get; init; } = string.Empty;

    public string FullPath { get; init; } = string.Empty;

    public string RelativePath { get; init; } = string.Empty;

    public string DirectoryPath { get; init; } = string.Empty;

    public long SizeBytes { get; init; }

    public string FormattedSize => PathSafetyGuard.FormatBytes(SizeBytes);

    public DateTime LastModifiedUtc { get; init; }

    public DateTime LastModifiedLocal => LastModifiedUtc.ToLocalTime();

    public string Sha256Hash { get; init; } = string.Empty;

    public bool IsPrimaryKeepRecommended { get; init; }
}

public sealed class DuplicateGroupResult
{
    public int GroupId { get; init; }

    public string Sha256Hash { get; init; } = string.Empty;

    public long FileSizeBytes { get; init; }

    public IReadOnlyList<DuplicateFileEntry> Files { get; init; } = [];

    public int CopyCount => Files.Count;

    public long ReclaimableBytes => Math.Max(0, CopyCount - 1) * FileSizeBytes;

    public string FormattedFileSize => PathSafetyGuard.FormatBytes(FileSizeBytes);

    public string FormattedReclaimableSize => PathSafetyGuard.FormatBytes(ReclaimableBytes);
}

public sealed class EmptyFolderCandidate
{
    public string FullPath { get; init; } = string.Empty;

    public string RelativePath { get; init; } = string.Empty;

    public DateTime LastModifiedUtc { get; init; }

    public DateTime LastModifiedLocal => LastModifiedUtc.ToLocalTime();
}

public sealed record EmptyFolderCleanupOutcome(
    string FullPath,
    string RelativePath,
    bool Removed,
    bool SentToRecycleBin,
    string Message);

public sealed class EmptyFolderCleanupResult
{
    public int RemovedCount { get; init; }

    public int FailedCount { get; init; }

    public string SummaryMessage { get; init; } = string.Empty;

    public IReadOnlyList<EmptyFolderCleanupOutcome> Outcomes { get; init; } = [];
}

public enum IntegrityVerificationStatus
{
    Computed,
    VerifiedMatch,
    HashMismatch,
    MissingFile
}

public sealed record FileIntegrityItem
{
    public string FileName { get; init; } = string.Empty;

    public string RelativePath { get; init; } = string.Empty;

    public string FullPath { get; init; } = string.Empty;

    public long SizeBytes { get; init; }

    public string FormattedSize => PathSafetyGuard.FormatBytes(SizeBytes);

    public DateTime LastModifiedUtc { get; init; }

    public string Sha256Hash { get; init; } = string.Empty;

    public string? ExpectedSha256Hash { get; init; }

    public IntegrityVerificationStatus Status { get; init; } = IntegrityVerificationStatus.Computed;

    public string StatusDisplay => Status switch
    {
        IntegrityVerificationStatus.VerifiedMatch => "Verified (SHA-256 match)",
        IntegrityVerificationStatus.HashMismatch => "Mismatch (modified or corrupted)",
        IntegrityVerificationStatus.MissingFile => "Missing file",
        _ => "Computed"
    };
}
