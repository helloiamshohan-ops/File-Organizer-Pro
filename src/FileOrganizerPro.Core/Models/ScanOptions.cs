namespace FileOrganizerPro.Core.Models;

public sealed class ScanOptions
{
    public string SourceFolderPath { get; init; } = string.Empty;

    public string? CustomDestinationRootPath { get; init; }

    public string? ProfileName { get; init; }

    public bool IncludeSubfolders { get; init; }

    public OperationMode OperationMode { get; init; } = OperationMode.Move;

    public CollisionPolicy CollisionPolicy { get; init; } = CollisionPolicy.Rename;

    public bool DetectDuplicates { get; init; }

    public bool OrganizeUnmatchedToOther { get; init; } = true;

    public bool SkipHiddenAndSystemFiles { get; init; } = true;

    public long? FilterMinSizeBytes { get; init; }

    public long? FilterMaxSizeBytes { get; init; }

    public int? FilterModifiedWithinDays { get; init; }

    public int MinimumFileAgeMinutes { get; init; }

    public IReadOnlyList<CategoryRule> CategoryRules { get; init; } = [];

    public IReadOnlyList<AdvancedOrganizationRule> AdvancedRules { get; init; } = [];

    public string? ProtectedAppDataPath { get; init; }
}

public sealed record ScanProgress(
    string Phase,
    int FilesDiscovered,
    string? CurrentItem = null);
