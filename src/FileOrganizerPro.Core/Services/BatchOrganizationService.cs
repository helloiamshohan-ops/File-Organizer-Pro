using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public sealed class BatchOrganizationService
{
    private readonly OrganizationExecutor _executor;
    private readonly OrganizationPlanner _planner;

    public BatchOrganizationService(OrganizationExecutor executor, OrganizationPlanner planner)
    {
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
        _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    }

    public async Task<BatchPreviewPlan> BuildBatchPreviewAsync(
        OrganizationProfile profile,
        IReadOnlyList<string> folderPaths,
        string? protectedAppDataPath = null,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(folderPaths);

        var allItems = new List<BatchJobPlanItem>();

        foreach (var folderPath in folderPaths)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var folderCheck = PathSafetyGuard.ValidateSourceFolder(folderPath, protectedAppDataPath);
            if (!folderCheck.IsValid || folderCheck.NormalizedPath is null)
            {
                allItems.Add(new BatchJobPlanItem
                {
                    FolderPath = folderPath,
                    ProfileName = profile.Name,
                    SafetyErrorMessage = folderCheck.ErrorMessage ?? "Invalid source folder.",
                    SafetyGuidance = "Select a different source folder that exists and is accessible."
                });
                continue;
            }

            var scanOptions = new ScanOptions
            {
                SourceFolderPath = folderCheck.NormalizedPath,
                CustomDestinationRootPath = profile.CustomDestinationRootPath,
                ProfileName = profile.Name,
                IncludeSubfolders = profile.IncludeSubfolders,
                OperationMode = profile.OperationMode,
                CollisionPolicy = profile.CollisionPolicy,
                DetectDuplicates = profile.DetectDuplicates,
                OrganizeUnmatchedToOther = profile.OrganizeUnmatchedToOther,
                SkipHiddenAndSystemFiles = profile.SkipHiddenAndSystemFiles,
                FilterMinSizeBytes = profile.FilterMinSizeBytes,
                FilterMaxSizeBytes = profile.FilterMaxSizeBytes,
                FilterModifiedWithinDays = profile.FilterModifiedWithinDays,
                ProtectedAppDataPath = protectedAppDataPath,
                CategoryRules = profile.Rules.Select(r => new CategoryRule
                {
                    Id = r.Id,
                    CategoryName = r.CategoryName,
                    DestinationFolderName = r.DestinationFolderName,
                    Extensions = r.Extensions,
                    IsEnabled = r.IsEnabled,
                    IsFallbackOther = r.IsFallbackRule,
                    BadgeKey = r.BadgeKey
                }).ToList(),
                AdvancedRules = profile.Rules
            };

            try
            {
                var plan = await _planner.BuildPreviewPlanAsync(scanOptions, progress, cancellationToken)
                    .ConfigureAwait(false);

                allItems.Add(new BatchJobPlanItem
                {
                    JobId = Guid.NewGuid().ToString("N"),
                    FolderPath = plan.SourceFolderPath,
                    ProfileName = profile.Name,
                    Plan = plan,
                    SafetyErrorMessage = null,
                    SafetyGuidance = null
                });
            }
            catch (Exception ex)
            {
                var classified = ErrorClassifier.Classify(ex);
                allItems.Add(new BatchJobPlanItem
                {
                    FolderPath = folderCheck.NormalizedPath,
                    ProfileName = profile.Name,
                    SafetyErrorMessage = classified.FriendlyMessage,
                    SafetyGuidance = classified.RecoveryGuidance
                });
            }
        }

        return new BatchPreviewPlan
        {
            Profile = profile,
            Jobs = allItems
        };
    }

    public async Task<BatchExecutionSummary> ExecuteBatchAsync(
        BatchPreviewPlan previewPlan,
        bool explicitReplaceConfirmationGranted,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(previewPlan);

        if (!previewPlan.CanStartBatch)
        {
            var reasons = new List<string>();
            if (previewPlan.TotalJobsCount == 0)
                reasons.Add("No folders were selected for the batch.");
            if (previewPlan.HasAnySafetyError)
                reasons.Add("One or more folders have unresolved safety errors.");
            if (previewPlan.TotalActionableFiles == 0 && !previewPlan.HasAnySafetyError)
                reasons.Add("No files are ready to organize in any selected folder.");

            throw new InvalidOperationException(
                "Batch cannot start: " + string.Join(" ", reasons) +
                " Fix each folder's safety error or adjust the selection before starting.");
        }

        if (previewPlan.RequiresExplicitReplaceConfirmation && !explicitReplaceConfirmationGranted)
        {
            throw new InvalidOperationException(
                "Batch cannot start: Replace collision policy requires explicit confirmation to overwrite existing files.");
        }

        var folderResults = new List<BatchFolderExecutionResult>();

        foreach (var job in previewPlan.Jobs.Where(j => !j.HasSafetyError && j.Plan is not null))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var operationId = Guid.NewGuid().ToString("N");
            var succeeded = 0;
            var skipped = 0;
            var failed = 0;

            try
            {
                var plan = job.Plan!;
                progress?.Report(new ScanProgress(
                    $"Organizing {Path.GetFileName(job.FolderPath)}...",
                    plan.ActionableCount,
                    job.FolderPath));

                var request = new ExecutionRequest
                {
                    Plan = plan,
                    ExplicitReplaceConfirmationGranted = explicitReplaceConfirmationGranted
                };

                var entry = await _executor.ExecuteAsync(request, null, cancellationToken)
                    .ConfigureAwait(false);

                succeeded = entry.Records.Count(r => r.Outcome == ExecutionOutcomeStatus.Succeeded);
                skipped = entry.Records.Count(r => r.Outcome == ExecutionOutcomeStatus.Skipped);
                failed = entry.Records.Count(r => r.Outcome == ExecutionOutcomeStatus.Failed);

                var state = entry.CompletionState switch
                {
                    RunCompletionState.Completed => RunCompletionState.Completed,
                    RunCompletionState.CompletedWithSkips => RunCompletionState.Completed,
                    RunCompletionState.PartiallyCompleted => RunCompletionState.PartiallyCompleted,
                    RunCompletionState.Cancelled => RunCompletionState.Failed,
                    _ => RunCompletionState.Failed
                };

                folderResults.Add(new BatchFolderExecutionResult(
                    job.FolderPath,
                    state,
                    succeeded,
                    skipped,
                    failed,
                    entry.SummaryMessage ?? $"{succeeded} file(s) organized, {failed} failed.",
                    entry.OperationId));
            }
            catch (OperationCanceledException)
            {
                folderResults.Add(new BatchFolderExecutionResult(
                    job.FolderPath,
                    RunCompletionState.Failed,
                    succeeded,
                    skipped,
                    failed,
                    "Batch was cancelled.",
                    operationId));
                break;
            }
            catch (Exception ex)
            {
                var classified = ErrorClassifier.Classify(ex);
                folderResults.Add(new BatchFolderExecutionResult(
                    job.FolderPath,
                    RunCompletionState.Failed,
                    succeeded,
                    skipped,
                    failed,
                    classified.FriendlyMessage,
                    operationId));
            }
        }

        var overallState = folderResults.All(r => r.CompletionState == RunCompletionState.Completed)
            ? RunCompletionState.Completed
            : folderResults.All(r => r.CompletionState == RunCompletionState.Failed)
                ? RunCompletionState.Failed
                : RunCompletionState.PartiallyCompleted;

        return new BatchExecutionSummary
        {
            OverallState = overallState,
            OverallSummary = $"{folderResults.Count} folder(s) processed: {folderResults.Sum(r => r.SucceededCount)} succeeded, {folderResults.Sum(r => r.FailedCount)} failed.",
            FolderResults = folderResults
        };
    }
}
