using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public sealed class UndoService
{
    private readonly OperationJournalService _journalService;
    private readonly LocalDiagnosticLogger? _logger;

    public UndoService(OperationJournalService journalService, LocalDiagnosticLogger? logger = null)
    {
        _journalService = journalService ?? throw new ArgumentNullException(nameof(journalService));
        _logger = logger;
    }

    public async Task<UndoEligibility> EvaluateLatestUndoEligibilityAsync(CancellationToken cancellationToken = default)
    {
        var latest = await _journalService.GetLatestEntryAsync(cancellationToken).ConfigureAwait(false);
        if (latest is null)
        {
            return new UndoEligibility
            {
                CanUndo = false,
                Reason = "No previous organization run is recorded yet."
            };
        }

        if (latest.WasUndone)
        {
            return new UndoEligibility
            {
                CanUndo = false,
                OperationId = latest.OperationId,
                SourceFolderPath = latest.SourceFolderPath,
                ExecutedAtUtc = latest.CompletedAtUtc ?? latest.StartedAtUtc,
                Reason = latest.UndoSummary ?? "The most recent operation has already been undone."
            };
        }

        if (latest.OperationMode == OperationMode.Copy)
        {
            return new UndoEligibility
            {
                CanUndo = false,
                OperationId = latest.OperationId,
                SourceFolderPath = latest.SourceFolderPath,
                ExecutedAtUtc = latest.CompletedAtUtc ?? latest.StartedAtUtc,
                Reason = "The most recent run used Copy mode. Your original files were never moved, and File Organizer Pro never deletes copied files automatically."
            };
        }

        if (latest.SucceededCount == 0)
        {
            return new UndoEligibility
            {
                CanUndo = false,
                OperationId = latest.OperationId,
                SourceFolderPath = latest.SourceFolderPath,
                ExecutedAtUtc = latest.CompletedAtUtc ?? latest.StartedAtUtc,
                Reason = "The most recent run did not move any files, so there is nothing to undo."
            };
        }

        if (latest.ReversibleCount == 0)
        {
            return new UndoEligibility
            {
                CanUndo = false,
                OperationId = latest.OperationId,
                SourceFolderPath = latest.SourceFolderPath,
                ExecutedAtUtc = latest.CompletedAtUtc ?? latest.StartedAtUtc,
                NonReversibleCount = latest.NonReversibleSucceededCount,
                Reason = "Undo is unavailable because the most recent run replaced existing destination files, which cannot be reversed reliably."
            };
        }

        string? partialWarning = latest.NonReversibleSucceededCount > 0
            ? $"{latest.ReversibleCount} moved file(s) can be returned to their original places, while {latest.NonReversibleSucceededCount} file(s) that replaced existing destination files cannot be reversed."
            : null;

        return new UndoEligibility
        {
            CanUndo = true,
            OperationId = latest.OperationId,
            SourceFolderPath = latest.SourceFolderPath,
            ExecutedAtUtc = latest.CompletedAtUtc ?? latest.StartedAtUtc,
            ReversibleCount = latest.ReversibleCount,
            NonReversibleCount = latest.NonReversibleSucceededCount,
            Reason = $"Ready to restore {latest.ReversibleCount} moved file(s) back to their original locations.",
            PartialUndoWarning = partialWarning
        };
    }

    public async Task<UndoResult> UndoLatestOperationAsync(
        IProgress<ExecutionProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var eligibility = await EvaluateLatestUndoEligibilityAsync(cancellationToken).ConfigureAwait(false);
        if (!eligibility.CanUndo)
        {
            return new UndoResult
            {
                OperationId = eligibility.OperationId ?? string.Empty,
                State = UndoCompletionState.NothingUndone,
                SummaryMessage = eligibility.Reason
            };
        }

        var latest = await _journalService.GetLatestEntryAsync(cancellationToken).ConfigureAwait(false);
        if (latest is null)
        {
            return new UndoResult
            {
                State = UndoCompletionState.NothingUndone,
                SummaryMessage = "No operation journal entry was found."
            };
        }

        return await Task.Run(async () =>
        {
            var normalizedRoot = PathSafetyGuard.NormalizeDirectoryPath(latest.SourceFolderPath);
            var succeededRecords = latest.Records
                .Where(r => r.Outcome == ExecutionOutcomeStatus.Succeeded)
                .Reverse()
                .ToList();

            var outcomes = new List<UndoItemOutcome>();
            var restoredCount = 0;
            var unrestoredCount = 0;
            var totalCount = succeededRecords.Count;
            var processed = 0;

            foreach (var record in succeededRecords)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    outcomes.Add(new UndoItemOutcome(
                        record.FileName,
                        record.SourcePath,
                        record.DestinationPath,
                        false,
                        "Undo was cancelled before restoring this file."));
                    unrestoredCount++;
                    continue;
                }

                if (!record.IsReversible)
                {
                    outcomes.Add(new UndoItemOutcome(
                        record.FileName,
                        record.SourcePath,
                        record.DestinationPath,
                        false,
                        record.IrreversibleReason ?? "This action cannot be reversed reliably."));
                    unrestoredCount++;
                    processed++;
                    continue;
                }

                var outcome = RestoreSingleRecord(record, normalizedRoot);
                outcomes.Add(outcome);
                processed++;

                if (outcome.Restored)
                {
                    restoredCount++;
                }
                else
                {
                    unrestoredCount++;
                }

                progress?.Report(new ExecutionProgress(
                    processed,
                    totalCount,
                    restoredCount,
                    0,
                    unrestoredCount,
                    $"Restoring {record.FileName}...",
                    record.FileName));
            }

            var removedDirs = CleanupEmptyCreatedDirectories(latest.CreatedDirectories, normalizedRoot);

            UndoCompletionState state;
            string summary;

            if (restoredCount > 0 && unrestoredCount == 0)
            {
                state = UndoCompletionState.FullyUndone;
                summary = $"Undo complete: all {restoredCount} file(s) were returned to their original locations.";
            }
            else if (restoredCount > 0 && unrestoredCount > 0)
            {
                state = UndoCompletionState.PartiallyUndone;
                summary = $"Partial undo complete: {restoredCount} file(s) were restored, while {unrestoredCount} file(s) were kept in place safely. Review details below.";
            }
            else
            {
                state = UndoCompletionState.Failed;
                summary = $"No files could be restored safely ({unrestoredCount} item(s) could not be moved back). Your files remain in their organized folders.";
            }

            if (restoredCount > 0)
            {
                latest.WasUndone = true;
                latest.UndoneAtUtc = DateTime.UtcNow;
                latest.UndoSummary = summary;
                await _journalService.SaveOrUpdateEntryAsync(latest, CancellationToken.None).ConfigureAwait(false);
            }

            _logger?.LogInfo($"Undo completed for {latest.OperationId}: state={state}, restored={restoredCount}, unrestored={unrestoredCount}.");

            return new UndoResult
            {
                OperationId = latest.OperationId,
                State = state,
                RestoredCount = restoredCount,
                UnrestoredCount = unrestoredCount,
                RemovedEmptyDirectoriesCount = removedDirs,
                SummaryMessage = summary,
                ItemOutcomes = outcomes
            };
        }, CancellationToken.None).ConfigureAwait(false);
    }

    private static UndoItemOutcome RestoreSingleRecord(FileOperationRecord record, string normalizedRoot)
    {
        try
        {
            var originalSource = PathSafetyGuard.NormalizeFilePath(record.SourcePath);
            var currentDest = PathSafetyGuard.NormalizeFilePath(record.DestinationPath);

            if (!PathSafetyGuard.IsStrictlyWithinScope(normalizedRoot, originalSource) ||
                !PathSafetyGuard.IsStrictlyWithinScope(normalizedRoot, currentDest))
            {
                return new UndoItemOutcome(
                    record.FileName,
                    originalSource,
                    currentDest,
                    false,
                    "Blocked because path resolved outside the organized folder.");
            }

            var destInfo = new FileInfo(currentDest);
            if (!destInfo.Exists)
            {
                return new UndoItemOutcome(
                    record.FileName,
                    originalSource,
                    currentDest,
                    false,
                    "File was moved, renamed, or deleted outside File Organizer Pro since organizing.");
            }

            if (PathSafetyGuard.IsSymbolicLinkOrJunction(destInfo))
            {
                return new UndoItemOutcome(
                    record.FileName,
                    originalSource,
                    currentDest,
                    false,
                    "Skipped because the organized item was replaced with a symbolic link.");
            }

            if (File.Exists(originalSource) || Directory.Exists(originalSource))
            {
                return new UndoItemOutcome(
                    record.FileName,
                    originalSource,
                    currentDest,
                    false,
                    "Another file or folder now exists at the original path; kept in category folder to prevent overwriting.");
            }

            var originalParent = Path.GetDirectoryName(originalSource);
            if (!string.IsNullOrEmpty(originalParent) && !Directory.Exists(originalParent))
            {
                Directory.CreateDirectory(originalParent);
            }

            File.Move(currentDest, originalSource, overwrite: false);

            return new UndoItemOutcome(
                record.FileName,
                originalSource,
                currentDest,
                true,
                "Restored to original location.");
        }
        catch (Exception ex)
        {
            var classified = ErrorClassifier.Classify(ex);
            return new UndoItemOutcome(
                record.FileName,
                record.SourcePath,
                record.DestinationPath,
                false,
                $"{classified.FriendlyMessage} {classified.RecoveryGuidance}");
        }
    }

    private static int CleanupEmptyCreatedDirectories(List<string> createdDirectories, string normalizedRoot)
    {
        var removedCount = 0;
        var orderedDeepestFirst = createdDirectories
            .OrderByDescending(d => d.Length)
            .ToList();

        foreach (var dir in orderedDeepestFirst)
        {
            try
            {
                var normalizedDir = PathSafetyGuard.NormalizeDirectoryPath(dir);
                if (!PathSafetyGuard.IsStrictlyWithinScope(normalizedRoot, normalizedDir))
                {
                    continue;
                }

                var dirInfo = new DirectoryInfo(normalizedDir);
                if (!dirInfo.Exists || PathSafetyGuard.IsSymbolicLinkOrJunction(dirInfo))
                {
                    continue;
                }

                if (!Directory.EnumerateFileSystemEntries(normalizedDir).Any())
                {
                    Directory.Delete(normalizedDir, recursive: false);
                    removedCount++;
                }
            }
            catch
            {
                // Leave directory intact if still in use or non-empty.
            }
        }

        return removedCount;
    }
}
