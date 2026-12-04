using System.Text.Json.Serialization;
using FileOrganizerPro.Core.Services;

namespace FileOrganizerPro.Core.Models;

public sealed class OrganizationProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Name { get; set; } = "Standard Cleanup";

    public string Description { get; set; } = string.Empty;

    public bool IsPinned { get; set; }

    public string? SourceFolderPath { get; set; }

    public string? CustomDestinationRootPath { get; set; }

    public OperationMode OperationMode { get; set; } = OperationMode.Move;

    public CollisionPolicy CollisionPolicy { get; set; } = CollisionPolicy.Rename;

    public bool IncludeSubfolders { get; set; }

    public bool DetectDuplicates { get; set; }

    public bool OrganizeUnmatchedToOther { get; set; } = true;

    public bool SkipHiddenAndSystemFiles { get; set; } = true;

    public long? FilterMinSizeBytes { get; set; }

    public long? FilterMaxSizeBytes { get; set; }

    public int? FilterModifiedWithinDays { get; set; }

    public bool AutoOrganizeInWatchMode { get; set; }

    public List<AdvancedOrganizationRule> Rules { get; set; } = [];

    [JsonIgnore]
    public string ModeAndPolicyDisplay => $"{OperationMode} • {CollisionPolicy} conflicts";

    public OrganizationProfile Clone()
    {
        return new OrganizationProfile
        {
            Id = Id,
            Name = Name,
            Description = Description,
            IsPinned = IsPinned,
            SourceFolderPath = SourceFolderPath,
            CustomDestinationRootPath = CustomDestinationRootPath,
            OperationMode = OperationMode,
            CollisionPolicy = CollisionPolicy,
            IncludeSubfolders = IncludeSubfolders,
            DetectDuplicates = DetectDuplicates,
            OrganizeUnmatchedToOther = OrganizeUnmatchedToOther,
            SkipHiddenAndSystemFiles = SkipHiddenAndSystemFiles,
            FilterMinSizeBytes = FilterMinSizeBytes,
            FilterMaxSizeBytes = FilterMaxSizeBytes,
            FilterModifiedWithinDays = FilterModifiedWithinDays,
            AutoOrganizeInWatchMode = AutoOrganizeInWatchMode,
            Rules = Rules.Select(r => r.Clone()).ToList()
        };
    }
}

public sealed class ExportedProfileEnvelope
{
    public string Format { get; set; } = "FileOrganizerPro.Profile";

    public int SchemaVersion { get; set; } = 2;

    public DateTime ExportedAtUtc { get; set; } = DateTime.UtcNow;

    public OrganizationProfile? Profile { get; set; }
}

public sealed class BatchJobPlanItem
{
    public string JobId { get; init; } = Guid.NewGuid().ToString("N");

    public string FolderPath { get; init; } = string.Empty;

    public string ProfileName { get; init; } = string.Empty;

    public OrganizationPlan? Plan { get; init; }

    public bool HasSafetyError => !string.IsNullOrWhiteSpace(SafetyErrorMessage);

    public string? SafetyErrorMessage { get; init; }

    public string? SafetyGuidance { get; init; }

    public int ActionableCount => Plan?.ActionableCount ?? 0;

    public int SkippedCount => Plan?.SkippedCount ?? 0;

    public int CollisionCount => Plan?.CollisionCount ?? 0;

    public long TotalActionableBytes => Plan?.TotalActionableBytes ?? 0;

    public string FormattedActionableBytes => PathSafetyGuard.FormatBytes(TotalActionableBytes);

    public string StatusSummary => HasSafetyError
        ? $"Blocked: {SafetyErrorMessage}"
        : $"{ActionableCount} to organize, {SkippedCount} untouched";
}

public sealed class BatchPreviewPlan
{
    public string BatchId { get; init; } = Guid.NewGuid().ToString("N");

    public DateTime CreatedAtUtc { get; init; } = DateTime.UtcNow;

    public OrganizationProfile Profile { get; init; } = new();

    public IReadOnlyList<BatchJobPlanItem> Jobs { get; init; } = [];

    public int TotalJobsCount => Jobs.Count;

    public int SafetyErrorJobsCount => Jobs.Count(j => j.HasSafetyError);

    public bool HasAnySafetyError => SafetyErrorJobsCount > 0;

    public int TotalActionableFiles => Jobs.Where(j => !j.HasSafetyError).Sum(j => j.ActionableCount);

    public int TotalSkippedFiles => Jobs.Where(j => !j.HasSafetyError).Sum(j => j.SkippedCount);

    public int TotalCollisions => Jobs.Where(j => !j.HasSafetyError).Sum(j => j.CollisionCount);

    public long TotalActionableBytes => Jobs.Where(j => !j.HasSafetyError).Sum(j => j.TotalActionableBytes);

    public string FormattedTotalActionableBytes => PathSafetyGuard.FormatBytes(TotalActionableBytes);

    public bool RequiresExplicitReplaceConfirmation =>
        Profile.CollisionPolicy == CollisionPolicy.Replace && TotalActionableFiles > 0;

    public bool CanStartBatch =>
        Jobs.Count > 0 &&
        !HasAnySafetyError &&
        TotalActionableFiles > 0;
}

public sealed record BatchFolderExecutionResult(
    string FolderPath,
    RunCompletionState CompletionState,
    int SucceededCount,
    int SkippedCount,
    int FailedCount,
    string SummaryMessage,
    string OperationId);

public sealed class BatchExecutionSummary
{
    public string BatchId { get; init; } = Guid.NewGuid().ToString("N");

    public DateTime CompletedAtUtc { get; init; } = DateTime.UtcNow;

    public RunCompletionState OverallState { get; init; }

    public string OverallSummary { get; init; } = string.Empty;

    public IReadOnlyList<BatchFolderExecutionResult> FolderResults { get; init; } = [];

    public int TotalSucceeded => FolderResults.Sum(r => r.SucceededCount);

    public int TotalSkipped => FolderResults.Sum(r => r.SkippedCount);

    public int TotalFailed => FolderResults.Sum(r => r.FailedCount);
}
