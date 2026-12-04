using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public sealed class OrganizationExecutor
{
    private readonly OperationJournalService _journalService;
    private readonly LocalDiagnosticLogger? _logger;

    public OrganizationExecutor(OperationJournalService journalService, LocalDiagnosticLogger? logger = null)
    {
        _journalService = journalService ?? throw new ArgumentNullException(nameof(journalService));
        _logger = logger;
    }

    public async Task<OperationJournalEntry> ExecuteAsync(
        ExecutionRequest request,
        IProgress<ExecutionProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Plan);

        var plan = request.Plan;

        if (plan.Options.CollisionPolicy == CollisionPolicy.Replace && !request.ExplicitReplaceConfirmationGranted)
        {
            throw new InvalidOperationException(
                "Explicit confirmation is required before running an operation with the 'Replace existing files' policy.");
        }

        var folderValidation = PathSafetyGuard.ValidateSourceFolder(
            plan.SourceFolderPath,
            plan.Options.ProtectedAppDataPath);
        if (!folderValidation.IsValid || folderValidation.NormalizedPath is null)
        {
            throw new InvalidOperationException(folderValidation.ErrorMessage ?? "Source folder is no longer valid.");
        }

        var normalizedRoot = folderValidation.NormalizedPath;
        var entry = new OperationJournalEntry
        {
            SourceFolderPath = normalizedRoot,
            OperationMode = plan.Options.OperationMode,
            CollisionPolicy = plan.Options.CollisionPolicy,
            IncludeSubfolders = plan.Options.IncludeSubfolders,
            CompletionState = RunCompletionState.InProgress,
            SummaryMessage = "Operation is currently running..."
        };

        await _journalService.SaveOrUpdateEntryAsync(entry, CancellationToken.None).ConfigureAwait(false);
        _logger?.LogInfo($"Started {entry.OperationMode} run {entry.OperationId} (Actionable={plan.ActionableCount}, Policy={entry.CollisionPolicy}).");

        return await Task.Run(async () =>
        {
            var actionableItems = plan.Items.Where(i => i.WillChangeDisk).ToList();
            var preSkippedItems = plan.Items.Where(i => !i.WillChangeDisk).ToList();

            foreach (var skipped in preSkippedItems)
            {
                entry.Records.Add(new FileOperationRecord
                {
                    FileName = skipped.FileName,
                    CategoryName = skipped.CategoryName,
                    OperationMode = plan.Options.OperationMode,
                    PlannedAction = skipped.PlannedAction,
                    SourcePath = skipped.SourceFullPath,
                    DestinationPath = skipped.PlannedDestinationFullPath,
                    SizeBytes = skipped.SizeBytes,
                    LastModifiedUtcTicks = skipped.LastModifiedUtc.Ticks,
                    Outcome = ExecutionOutcomeStatus.Skipped,
                    StatusMessage = skipped.StatusExplanation,
                    IsReversible = false,
                    IrreversibleReason = "File was skipped and not modified."
                });
            }

            var totalActionable = actionableItems.Count;
            var processedActionable = 0;
            var succeededActionable = 0;
            var skippedActionable = 0;
            var failedActionable = 0;
            var wasCancelled = false;

            progress?.Report(new ExecutionProgress(
                0,
                totalActionable,
                0,
                preSkippedItems.Count,
                0,
                totalActionable == 0 ? "Nothing to change." : "Preparing file operations..."));

            for (var index = 0; index < actionableItems.Count; index++)
            {
                var item = actionableItems[index];

                if (cancellationToken.IsCancellationRequested)
                {
                    wasCancelled = true;
                    for (var remIndex = index; remIndex < actionableItems.Count; remIndex++)
                    {
                        var remaining = actionableItems[remIndex];
                        entry.Records.Add(new FileOperationRecord
                        {
                            FileName = remaining.FileName,
                            CategoryName = remaining.CategoryName,
                            OperationMode = plan.Options.OperationMode,
                            PlannedAction = remaining.PlannedAction,
                            SourcePath = remaining.SourceFullPath,
                            DestinationPath = remaining.PlannedDestinationFullPath,
                            SizeBytes = remaining.SizeBytes,
                            Outcome = ExecutionOutcomeStatus.Cancelled,
                            StatusMessage = "Cancelled safely before this file was touched.",
                            IsReversible = false,
                            IrreversibleReason = "Operation cancelled before processing."
                        });
                    }

                    break;
                }

                var record = ProcessSingleItem(
                    item,
                    normalizedRoot,
                    plan.Options,
                    entry.CreatedDirectories);

                entry.Records.Add(record);
                processedActionable++;

                switch (record.Outcome)
                {
                    case ExecutionOutcomeStatus.Succeeded:
                        succeededActionable++;
                        break;
                    case ExecutionOutcomeStatus.Skipped:
                        skippedActionable++;
                        break;
                    case ExecutionOutcomeStatus.Failed:
                        failedActionable++;
                        _logger?.LogWarning($"Item failed in run {entry.OperationId}: code={record.ErrorCode}");
                        break;
                }

                await _journalService.SaveOrUpdateEntryAsync(entry, CancellationToken.None).ConfigureAwait(false);

                progress?.Report(new ExecutionProgress(
                    processedActionable,
                    totalActionable,
                    succeededActionable,
                    preSkippedItems.Count + skippedActionable,
                    failedActionable,
                    $"{record.Outcome}: {item.FileName}",
                    item.SourceRelativePath));
            }

            entry.CompletedAtUtc = DateTime.UtcNow;
            var totalSkips = preSkippedItems.Count + skippedActionable;

            if (wasCancelled)
            {
                entry.CompletionState = RunCompletionState.Cancelled;
                entry.SummaryMessage = succeededActionable > 0
                    ? $"Cancelled safely by user. {succeededActionable} file(s) completed before stopping; remaining files were left untouched."
                    : "Cancelled safely before any files were changed.";
            }
            else if (failedActionable > 0 && succeededActionable > 0)
            {
                entry.CompletionState = RunCompletionState.PartiallyCompleted;
                entry.SummaryMessage =
                    $"Partially completed: {succeededActionable} file(s) organized, {failedActionable} failed, and {totalSkips} skipped. Review failed items below for recovery steps.";
            }
            else if (failedActionable > 0 && succeededActionable == 0)
            {
                entry.CompletionState = RunCompletionState.Failed;
                entry.SummaryMessage =
                    $"Could not organize files: {failedActionable} file(s) failed and {totalSkips} skipped. No files were lost.";
            }
            else if (totalSkips > 0)
            {
                entry.CompletionState = RunCompletionState.CompletedWithSkips;
                entry.SummaryMessage =
                    $"Completed safely: {succeededActionable} file(s) organized and {totalSkips} file(s) left untouched.";
            }
            else
            {
                entry.CompletionState = RunCompletionState.Completed;
                entry.SummaryMessage = totalActionable == 0
                    ? "No files needed organizing in this folder."
                    : $"Successfully organized all {succeededActionable} file(s).";
            }

            await _journalService.SaveOrUpdateEntryAsync(entry, CancellationToken.None).ConfigureAwait(false);
            _logger?.LogInfo($"Finished run {entry.OperationId} with state {entry.CompletionState} (Succeeded={succeededActionable}, Failed={failedActionable}, Skipped={totalSkips}).");

            return entry;
        }, CancellationToken.None).ConfigureAwait(false);
    }

    private static FileOperationRecord ProcessSingleItem(
        FilePreviewItem item,
        string normalizedRoot,
        ScanOptions options,
        List<string> createdDirectories)
    {
        try
        {
            var sourceFull = PathSafetyGuard.NormalizeFilePath(item.SourceFullPath);
            var destDirFull = PathSafetyGuard.NormalizeDirectoryPath(item.DestinationFolderFullPath);
            var plannedDestFull = PathSafetyGuard.NormalizeFilePath(item.PlannedDestinationFullPath);

            if (!PathSafetyGuard.IsStrictlyWithinScope(normalizedRoot, sourceFull) ||
                !PathSafetyGuard.IsStrictlyWithinScope(normalizedRoot, destDirFull) ||
                !PathSafetyGuard.IsStrictlyWithinScope(normalizedRoot, plannedDestFull))
            {
                return CreateFailureRecord(
                    item,
                    options.OperationMode,
                    "OUT_OF_SCOPE",
                    "Blocked because source or destination resolved outside the selected folder.",
                    "Make sure no shortcut or external path manipulation occurred, then preview again.");
            }

            if (PathSafetyGuard.IsProtectedAppPath(sourceFull, options.ProtectedAppDataPath) ||
                PathSafetyGuard.IsProtectedAppPath(plannedDestFull, options.ProtectedAppDataPath))
            {
                return new FileOperationRecord
                {
                    FileName = item.FileName,
                    CategoryName = item.CategoryName,
                    OperationMode = options.OperationMode,
                    PlannedAction = item.PlannedAction,
                    SourcePath = sourceFull,
                    DestinationPath = plannedDestFull,
                    Outcome = ExecutionOutcomeStatus.Skipped,
                    StatusMessage = "Protected File Organizer Pro internal file skipped.",
                    IsReversible = false,
                    IrreversibleReason = "Protected internal file was not modified."
                };
            }

            var sourceInfo = new FileInfo(sourceFull);
            if (!sourceInfo.Exists)
            {
                throw new FileNotFoundException("Source file no longer exists.", sourceFull);
            }

            if (PathSafetyGuard.IsSymbolicLinkOrJunction(sourceInfo))
            {
                return new FileOperationRecord
                {
                    FileName = item.FileName,
                    CategoryName = item.CategoryName,
                    OperationMode = options.OperationMode,
                    PlannedAction = PlannedActionType.SkipSymbolicLink,
                    SourcePath = sourceFull,
                    DestinationPath = plannedDestFull,
                    Outcome = ExecutionOutcomeStatus.Skipped,
                    StatusMessage = "Skipped because file became a symbolic link.",
                    IsReversible = false,
                    IrreversibleReason = "Symbolic link was not modified."
                };
            }

            EnsureDestinationDirectorySafe(destDirFull, createdDirectories);

            var actualDestination = plannedDestFull;
            if (Directory.Exists(actualDestination))
            {
                return CreateFailureRecord(
                    item,
                    options.OperationMode,
                    "DESTINATION_IS_FOLDER",
                    "A subfolder with the exact same name as this file exists at the destination.",
                    "Switch collision handling to 'Rename incoming file' or rename the conflicting subfolder.");
            }

            var destinationExistsNow = File.Exists(actualDestination);
            var overwroteExisting = false;

            if (destinationExistsNow)
            {
                var existingDestInfo = new FileInfo(actualDestination);
                if (PathSafetyGuard.IsSymbolicLinkOrJunction(existingDestInfo))
                {
                    return CreateFailureRecord(
                        item,
                        options.OperationMode,
                        "DESTINATION_SYMLINK",
                        "Blocked because the existing destination item is a symbolic link.",
                        "Use 'Rename incoming file' or remove the symbolic link manually.");
                }

                switch (options.CollisionPolicy)
                {
                    case CollisionPolicy.Skip:
                        return new FileOperationRecord
                        {
                            FileName = item.FileName,
                            CategoryName = item.CategoryName,
                            OperationMode = options.OperationMode,
                            PlannedAction = PlannedActionType.SkipCollision,
                            SourcePath = sourceFull,
                            DestinationPath = actualDestination,
                            SizeBytes = sourceInfo.Length,
                            LastModifiedUtcTicks = sourceInfo.LastWriteTimeUtc.Ticks,
                            Outcome = ExecutionOutcomeStatus.Skipped,
                            StatusMessage = "Skipped because a file with the same name already exists in the destination folder.",
                            IsReversible = false,
                            IrreversibleReason = "File was skipped and not modified."
                        };

                    case CollisionPolicy.Rename:
                        actualDestination = PathSafetyGuard.ResolveUniqueDestinationPath(
                            destDirFull,
                            Path.GetFileName(sourceFull));
                        break;

                    case CollisionPolicy.Replace:
                        overwroteExisting = true;
                        break;
                }
            }

            if (options.OperationMode == OperationMode.Move)
            {
                File.Move(sourceFull, actualDestination, overwrite: overwroteExisting);
            }
            else
            {
                File.Copy(sourceFull, actualDestination, overwrite: overwroteExisting);
            }

            var finalDestInfo = new FileInfo(actualDestination);
            var isReversible = options.OperationMode == OperationMode.Move && !overwroteExisting;
            var irreversibleReason = isReversible
                ? null
                : overwroteExisting
                    ? "Replaced an existing destination file; overwritten data cannot be restored automatically."
                    : "Copy mode leaves your original files untouched; File Organizer Pro never deletes copied files automatically.";

            var actionVerb = options.OperationMode == OperationMode.Move ? "Moved" : "Copied";
            var renamedNote = !string.Equals(
                Path.GetFileName(sourceFull),
                Path.GetFileName(actualDestination),
                StringComparison.Ordinal)
                ? $" as '{Path.GetFileName(actualDestination)}'"
                : string.Empty;

            return new FileOperationRecord
            {
                FileName = item.FileName,
                CategoryName = item.CategoryName,
                OperationMode = options.OperationMode,
                PlannedAction = item.PlannedAction,
                SourcePath = sourceFull,
                DestinationPath = actualDestination,
                SizeBytes = finalDestInfo.Exists ? finalDestInfo.Length : sourceInfo.Length,
                LastModifiedUtcTicks = finalDestInfo.Exists ? finalDestInfo.LastWriteTimeUtc.Ticks : sourceInfo.LastWriteTimeUtc.Ticks,
                Outcome = ExecutionOutcomeStatus.Succeeded,
                StatusMessage = $"{actionVerb} to '{item.DestinationFolderName}'{renamedNote}.",
                ExecutedAtUtc = DateTime.UtcNow,
                OverwroteExistingFile = overwroteExisting,
                IsReversible = isReversible,
                IrreversibleReason = irreversibleReason
            };
        }
        catch (Exception ex)
        {
            var classified = ErrorClassifier.Classify(ex);
            return CreateFailureRecord(
                item,
                options.OperationMode,
                classified.Code,
                classified.FriendlyMessage,
                classified.RecoveryGuidance);
        }
    }

    private static void EnsureDestinationDirectorySafe(string destDirFull, List<string> createdDirectories)
    {
        var dirInfo = new DirectoryInfo(destDirFull);
        if (dirInfo.Exists)
        {
            if (PathSafetyGuard.IsSymbolicLinkOrJunction(dirInfo))
            {
                throw new IOException("Destination category folder is a symbolic link or junction.");
            }

            return;
        }

        Directory.CreateDirectory(destDirFull);
        if (!createdDirectories.Contains(destDirFull, PathSafetyGuard.PathComparer))
        {
            createdDirectories.Add(destDirFull);
        }
    }

    private static FileOperationRecord CreateFailureRecord(
        FilePreviewItem item,
        OperationMode operationMode,
        string errorCode,
        string message,
        string guidance)
    {
        return new FileOperationRecord
        {
            FileName = item.FileName,
            CategoryName = item.CategoryName,
            OperationMode = operationMode,
            PlannedAction = item.PlannedAction,
            SourcePath = item.SourceFullPath,
            DestinationPath = item.PlannedDestinationFullPath,
            SizeBytes = item.SizeBytes,
            LastModifiedUtcTicks = item.LastModifiedUtc.Ticks,
            Outcome = ExecutionOutcomeStatus.Failed,
            StatusMessage = message,
            ErrorCode = errorCode,
            RecoveryGuidance = guidance,
            ExecutedAtUtc = DateTime.UtcNow,
            IsReversible = false,
            IrreversibleReason = "Operation failed before completing."
        };
    }
}
