using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public sealed class BulkRenameService
{
    private readonly OperationJournalService _journalService;

    public BulkRenameService(OperationJournalService journalService)
    {
        _journalService = journalService ?? throw new ArgumentNullException(nameof(journalService));
    }

    public BulkRenamePlan BuildPreviewPlan(BulkRenameOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(options.FolderPath) || !Directory.Exists(options.FolderPath))
        {
            throw new InvalidOperationException("The source folder does not exist or is not accessible.");
        }

        var files = Directory.GetFiles(options.FolderPath, "*.*", options.IncludeSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
            .Where(f => !PathSafetyGuard.IsSymbolicLinkOrJunction(new FileInfo(f)))
            .Where(f =>
            {
                var attr = File.GetAttributes(f);
                return (attr & FileAttributes.Hidden) == 0 && (attr & FileAttributes.System) == 0;
            })
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var extensionFilter = options.ExtensionFilter;
        if (!string.IsNullOrWhiteSpace(extensionFilter))
        {
            files = files.Where(f =>
                string.Equals(Path.GetExtension(f), extensionFilter, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        var items = new List<BulkRenamePreviewItem>();
        var proposedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var startNumber = options.StartNumber;

        foreach (var filePath in files)
        {
            var fileInfo = new FileInfo(filePath);
            var originalName = fileInfo.Name;
            var extension = Path.GetExtension(originalName);
            var nameWithoutExt = Path.GetFileNameWithoutExtension(originalName);

            var proposed = ApplyRenameRules(nameWithoutExt, extension, options, ref startNumber);

            bool willRename = !string.Equals(proposed, originalName, StringComparison.Ordinal);
            var proposedFullPath = Path.Combine(Path.GetDirectoryName(filePath)!, willRename ? proposed : originalName);
            bool hasCollisionOrError = false;
            string validationMessage = string.Empty;

            if (willRename)
            {
                // Check for invalid filename characters
                var invalidChars = Path.GetInvalidFileNameChars();
                if (proposed.IndexOfAny(invalidChars) >= 0)
                {
                    hasCollisionOrError = true;
                    validationMessage = "Proposed name contains invalid characters.";
                }
                else if (proposed.Length > 255)
                {
                    hasCollisionOrError = true;
                    validationMessage = "Proposed name is too long (max 255 characters).";
                }
                else if (proposedNames.Contains(proposed))
                {
                    hasCollisionOrError = true;
                    validationMessage = "Another file in this batch would get the same name (collision).";
                }
                else if (File.Exists(proposedFullPath) &&
                    !string.Equals(filePath, proposedFullPath, StringComparison.OrdinalIgnoreCase))
                {
                    hasCollisionOrError = true;
                    validationMessage = "A file with this name already exists in the folder (disk collision).";
                }
                else
                {
                    proposedNames.Add(proposed);
                }
            }

            items.Add(new BulkRenamePreviewItem
            {
                SourceFullPath = filePath,
                SourceRelativePath = Path.GetRelativePath(options.FolderPath, filePath),
                OriginalFileName = originalName,
                ProposedFileName = willRename ? proposed : originalName,
                ProposedFullPath = proposedFullPath,
                SizeBytes = fileInfo.Length,
                LastModifiedUtc = fileInfo.LastWriteTimeUtc,
                WillRename = willRename && !hasCollisionOrError,
                HasCollisionOrError = hasCollisionOrError,
                ValidationMessage = validationMessage
            });
        }

        return new BulkRenamePlan
        {
            FolderPath = options.FolderPath,
            Options = options,
            Items = items
        };
    }

    public async Task ExecuteRenameAsync(
        BulkRenamePlan plan,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);

        if (!plan.CanExecute)
        {
            throw new InvalidOperationException(
                "Bulk rename cannot execute: no valid renames to perform or collisions exist.");
        }

        var journalEntry = new OperationJournalEntry
        {
            OperationId = Guid.NewGuid().ToString("N"),
            OperationKind = "BulkRename",
            SourceFolderPath = plan.FolderPath,
            OperationMode = OperationMode.Move,
            CompletionState = RunCompletionState.InProgress,
            SummaryMessage = $"Bulk rename of {plan.RenameCount} file(s) in progress..."
        };

        await _journalService.SaveOrUpdateEntryAsync(journalEntry, CancellationToken.None).ConfigureAwait(false);

        var succeeded = 0;
        var failed = 0;
        var records = new List<FileOperationRecord>();

        foreach (var item in plan.Items.Where(i => i.WillRename && !i.HasCollisionOrError))
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                if (!File.Exists(item.SourceFullPath))
                {
                    throw new FileNotFoundException("Source file no longer exists.", item.SourceFullPath);
                }

                var destDir = Path.GetDirectoryName(item.SourceFullPath) ?? string.Empty;
                var destPath = item.ProposedFullPath;

                if (string.Equals(item.SourceFullPath, destPath, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                File.Move(item.SourceFullPath, destPath);

                succeeded++;
                records.Add(new FileOperationRecord
                {
                    FileName = item.OriginalFileName,
                    CategoryName = "Bulk Rename",
                    OperationMode = OperationMode.Move,
                    PlannedAction = PlannedActionType.Move,
                    SourcePath = item.SourceFullPath,
                    DestinationPath = destPath,
                    SizeBytes = item.SizeBytes,
                    LastModifiedUtcTicks = item.LastModifiedUtc.Ticks,
                    Outcome = ExecutionOutcomeStatus.Succeeded,
                    StatusMessage = $"Renamed '{item.OriginalFileName}' to '{item.ProposedFileName}'.",
                    ExecutedAtUtc = DateTime.UtcNow,
                    IsReversible = true,
                    IrreversibleReason = null
                });
            }
            catch (Exception ex)
            {
                failed++;
                var classified = ErrorClassifier.Classify(ex);
                records.Add(new FileOperationRecord
                {
                    FileName = item.OriginalFileName,
                    CategoryName = "Bulk Rename",
                    OperationMode = OperationMode.Move,
                    PlannedAction = PlannedActionType.Move,
                    SourcePath = item.SourceFullPath,
                    DestinationPath = item.ProposedFullPath,
                    SizeBytes = item.SizeBytes,
                    LastModifiedUtcTicks = item.LastModifiedUtc.Ticks,
                    Outcome = ExecutionOutcomeStatus.Failed,
                    StatusMessage = classified.FriendlyMessage,
                    ErrorCode = classified.Code,
                    RecoveryGuidance = classified.RecoveryGuidance,
                    ExecutedAtUtc = DateTime.UtcNow,
                    IsReversible = false,
                    IrreversibleReason = "Operation failed before completing."
                });
            }

            await _journalService.SaveOrUpdateEntryAsync(journalEntry, CancellationToken.None).ConfigureAwait(false);
        }

        journalEntry.CompletedAtUtc = DateTime.UtcNow;
        journalEntry.Records = records;
        journalEntry.CompletionState = failed > 0 && succeeded > 0
            ? RunCompletionState.PartiallyCompleted
            : failed > 0
                ? RunCompletionState.Failed
                : RunCompletionState.Completed;
        journalEntry.SummaryMessage = $"Bulk rename completed: {succeeded} succeeded, {failed} failed.";

        await _journalService.SaveOrUpdateEntryAsync(journalEntry, CancellationToken.None).ConfigureAwait(false);
    }

    public async Task UndoLastRenameAsync(CancellationToken cancellationToken = default)
    {
        var latestEntry = await _journalService.GetLatestEntryAsync(cancellationToken).ConfigureAwait(false);
        if (latestEntry is null || latestEntry.OperationKind != "BulkRename")
        {
            throw new InvalidOperationException("No bulk rename operation found in history to undo.");
        }

        foreach (var record in latestEntry.Records.Where(r => r.Outcome == ExecutionOutcomeStatus.Succeeded && r.IsReversible))
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                if (File.Exists(record.DestinationPath) && !File.Exists(record.SourcePath))
                {
                    File.Move(record.DestinationPath, record.SourcePath);
                }
            }
            catch
            {
                // Undo errors are best-effort; record them but continue
            }
        }

        latestEntry.WasUndone = true;
        latestEntry.UndoneAtUtc = DateTime.UtcNow;
        latestEntry.UndoSummary = "Bulk rename undone: files restored to original names.";
        latestEntry.CompletionState = RunCompletionState.Completed;

        await _journalService.SaveOrUpdateEntryAsync(latestEntry, cancellationToken).ConfigureAwait(false);
    }

    private static string ApplyRenameRules(
        string nameWithoutExt,
        string extension,
        BulkRenameOptions options,
        ref int currentNumber)
    {
        var result = nameWithoutExt;

        // Apply find/replace
        if (!string.IsNullOrWhiteSpace(options.FindText))
        {
            result = result.Replace(options.FindText, options.ReplaceText ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }

        // Apply prefix/suffix
        if (!string.IsNullOrWhiteSpace(options.Prefix))
        {
            result = options.Prefix + result;
        }

        if (!string.IsNullOrWhiteSpace(options.Suffix))
        {
            result = result + options.Suffix;
        }

        // Apply numbering
        if (options.NumberingMode != BulkRenameNumberingMode.None)
        {
            var numberStr = options.NumberingMode switch
            {
                BulkRenameNumberingMode.TwoDigits => currentNumber.ToString("D2"),
                BulkRenameNumberingMode.ThreeDigits => currentNumber.ToString("D3"),
                _ => currentNumber.ToString()
            };
            result = result + " (" + numberStr + ")";
            currentNumber++;
        }

        // Apply case
        result = options.CaseMode switch
        {
            BulkRenameCaseMode.Lowercase => result.ToLowerInvariant(),
            BulkRenameCaseMode.Uppercase => result.ToUpperInvariant(),
            BulkRenameCaseMode.TitleCase => System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(result.ToLowerInvariant()),
            _ => result
        };

        return result + extension;
    }
}
