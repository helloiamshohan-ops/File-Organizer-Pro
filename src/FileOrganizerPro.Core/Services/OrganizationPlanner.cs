using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public sealed class OrganizationPlanner
{
    private static readonly HashSet<string> WindowsShellMetadataFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "desktop.ini",
        "thumbs.db",
        "ehthumbs.db"
    };

    public async Task<OrganizationPlan> BuildPreviewPlanAsync(
        ScanOptions options,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        var folderCheck = PathSafetyGuard.ValidateSourceFolder(options.SourceFolderPath, options.ProtectedAppDataPath);
        if (!folderCheck.IsValid || folderCheck.NormalizedPath is null)
        {
            throw new InvalidOperationException(folderCheck.ErrorMessage ?? "Invalid source folder.");
        }

        var advancedRules = options.AdvancedRules ?? [];
        var categoryRules = options.CategoryRules ?? [];

        if (advancedRules.Count > 0)
        {
            var ruleCheck = RuleValidator.ValidateRules(categoryRules);
            if (!ruleCheck.IsValid)
            {
                throw new InvalidOperationException(string.Join(" ", ruleCheck.Errors));
            }

            var conflictWarnings = RuleConflictAnalyzer.Analyze(advancedRules);
            var conflictErrors = conflictWarnings.Where(w => w.Severity == RuleConflictSeverity.Error).ToList();
            if (conflictErrors.Count > 0)
            {
                throw new InvalidOperationException(string.Join(" ", conflictErrors.Select(w => w.Issue)));
            }
        }
        else
        {
            var ruleCheck = RuleValidator.ValidateRules(categoryRules);
            if (!ruleCheck.IsValid)
            {
                throw new InvalidOperationException(string.Join(" ", ruleCheck.Errors));
            }
        }

        return await Task.Run(async () =>
        {
            var normalizedRoot = folderCheck.NormalizedPath;
            var issues = new List<ScanIssue>();
            var previewItems = new List<FilePreviewItem>();
            var reservedDestinations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var topLevelDestinationFolders = BuildDestinationFolderSet(normalizedRoot, categoryRules, advancedRules);
            var excludedDestinationFoldersCount = 0;

            var directoriesToScan = new Queue<DirectoryInfo>();
            directoriesToScan.Enqueue(new DirectoryInfo(normalizedRoot));

            var discoveredFiles = new List<FileInfo>();

            while (directoriesToScan.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var currentDir = directoriesToScan.Dequeue();

                FileInfo[] filesInDir;
                try
                {
                    filesInDir = currentDir.GetFiles();
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or PathTooLongException)
                {
                    var classified = ErrorClassifier.Classify(ex);
                    issues.Add(new ScanIssue(
                        currentDir.FullName,
                        GetSafeRelativePath(normalizedRoot, currentDir.FullName),
                        MapIssueKind(ex),
                        classified.FriendlyMessage,
                        classified.RecoveryGuidance));
                    continue;
                }

                foreach (var file in filesInDir.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    discoveredFiles.Add(file);

                    if (discoveredFiles.Count % 25 == 0)
                    {
                        progress?.Report(new ScanProgress(
                            "Scanning folder...",
                            discoveredFiles.Count,
                            GetSafeRelativePath(normalizedRoot, file.FullName)));
                    }
                }

                if (!options.IncludeSubfolders)
                {
                    continue;
                }

                DirectoryInfo[] subDirs;
                try
                {
                    subDirs = currentDir.GetDirectories();
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or PathTooLongException)
                {
                    var classified = ErrorClassifier.Classify(ex);
                    issues.Add(new ScanIssue(
                        currentDir.FullName,
                        GetSafeRelativePath(normalizedRoot, currentDir.FullName),
                        MapIssueKind(ex),
                        classified.FriendlyMessage,
                        classified.RecoveryGuidance));
                    continue;
                }

                foreach (var subDir in subDirs.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    string normalizedSubDir;
                    try
                    {
                        normalizedSubDir = PathSafetyGuard.NormalizeDirectoryPath(subDir.FullName);
                    }
                    catch (Exception ex) when (ex is ArgumentException or PathTooLongException or IOException)
                    {
                        var classified = ErrorClassifier.Classify(ex);
                        issues.Add(new ScanIssue(
                            subDir.FullName,
                            subDir.Name,
                            ScanIssueKind.PathTooLong,
                            classified.FriendlyMessage,
                            classified.RecoveryGuidance));
                        continue;
                    }

                    if (!PathSafetyGuard.IsStrictlyWithinScope(normalizedRoot, normalizedSubDir))
                    {
                        continue;
                    }

                    if (PathSafetyGuard.IsProtectedAppPath(normalizedSubDir, options.ProtectedAppDataPath))
                    {
                        continue;
                    }

                    if (PathSafetyGuard.IsSymbolicLinkOrJunction(subDir))
                    {
                        issues.Add(new ScanIssue(
                            normalizedSubDir,
                            GetSafeRelativePath(normalizedRoot, normalizedSubDir),
                            ScanIssueKind.SymbolicLinkSkipped,
                            "Skipped symbolic link / folder junction to stay strictly inside the selected folder.",
                            "Organize the linked target folder directly if you also want its files organized."));
                        continue;
                    }

                    if (topLevelDestinationFolders.Contains(normalizedSubDir))
                    {
                        excludedDestinationFoldersCount++;
                        continue;
                    }

                    if (options.SkipHiddenAndSystemFiles && IsHiddenOrSystem(subDir))
                    {
                        continue;
                    }

                    directoriesToScan.Enqueue(subDir);
                }
            }

            foreach (var file in discoveredFiles)
            {
                cancellationToken.ThrowIfCancellationRequested();

                string sourceFullPath;
                try
                {
                    sourceFullPath = PathSafetyGuard.NormalizeFilePath(file.FullName);
                }
                catch (Exception ex) when (ex is ArgumentException or PathTooLongException or IOException)
                {
                    var classified = ErrorClassifier.Classify(ex);
                    issues.Add(new ScanIssue(
                        file.FullName,
                        file.Name,
                        ScanIssueKind.PathTooLong,
                        classified.FriendlyMessage,
                        classified.RecoveryGuidance));
                    continue;
                }

                if (!PathSafetyGuard.IsStrictlyWithinScope(normalizedRoot, sourceFullPath))
                {
                    continue;
                }

                var relativeSource = GetSafeRelativePath(normalizedRoot, sourceFullPath);
                var extension = CategoryRule.NormalizeExtension(file.Extension);
                long fileLength = 0;
                var lastWriteUtc = DateTime.UtcNow;

                try
                {
                    fileLength = file.Length;
                    lastWriteUtc = file.LastWriteTimeUtc;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    _ = ex;
                }

                if (PathSafetyGuard.IsProtectedAppPath(sourceFullPath, options.ProtectedAppDataPath))
                {
                    previewItems.Add(CreateSkippedItem(
                        file.Name,
                        extension,
                        sourceFullPath,
                        relativeSource,
                        fileLength,
                        lastWriteUtc,
                        PlannedActionType.SkipProtectedAppFile,
                        "Protected File Organizer Pro internal file is never moved.",
                        ruleExplanation: null,
                        matchedRuleName: string.Empty,
                        matchedRuleId: null));
                    continue;
                }

                if (PathSafetyGuard.IsSymbolicLinkOrJunction(file))
                {
                    issues.Add(new ScanIssue(
                        sourceFullPath,
                        relativeSource,
                        ScanIssueKind.SymbolicLinkSkipped,
                        "Symbolic link file was skipped for safety.",
                        "File Organizer Pro never follows symbolic links outside the selected folder."));

                    previewItems.Add(CreateSkippedItem(
                        file.Name,
                        extension,
                        sourceFullPath,
                        relativeSource,
                        fileLength,
                        lastWriteUtc,
                        PlannedActionType.SkipSymbolicLink,
                        "Symbolic link skipped to prevent modifying targets outside the selected folder.",
                        ruleExplanation: null,
                        matchedRuleName: string.Empty,
                        matchedRuleId: null));
                    continue;
                }

                if (options.SkipHiddenAndSystemFiles &&
                    (IsHiddenOrSystem(file) || WindowsShellMetadataFiles.Contains(file.Name)))
                {
                    previewItems.Add(CreateSkippedItem(
                        file.Name,
                        extension,
                        sourceFullPath,
                        relativeSource,
                        fileLength,
                        lastWriteUtc,
                        PlannedActionType.SkipHiddenOrSystem,
                        "Hidden or Windows system metadata file skipped.",
                        ruleExplanation: null,
                        matchedRuleName: string.Empty,
                        matchedRuleId: null));
                    continue;
                }

                var filterExplanation = GetFilterSkipExplanation(options, fileLength, lastWriteUtc);
                if (filterExplanation is not null)
                {
                    previewItems.Add(CreateSkippedItem(
                        file.Name,
                        extension,
                        sourceFullPath,
                        relativeSource,
                        fileLength,
                        lastWriteUtc,
                        PlannedActionType.SkipFilteredOut,
                        filterExplanation,
                        ruleExplanation: filterExplanation,
                        matchedRuleName: string.Empty,
                        matchedRuleId: null));
                    continue;
                }

                var match = ClassifyFile(
                    file.Name,
                    extension,
                    fileLength,
                    lastWriteUtc,
                    advancedRules,
                    categoryRules,
                    options.OrganizeUnmatchedToOther,
                    out var ruleExplanation,
                    out var matchedRuleName,
                    out var matchedRuleId);

                if (match is null)
                {
                    previewItems.Add(CreateSkippedItem(
                        file.Name,
                        extension,
                        sourceFullPath,
                        relativeSource,
                        fileLength,
                        lastWriteUtc,
                        PlannedActionType.SkipUnmatchedExtension,
                        ruleExplanation ?? "No enabled category matches this extension and 'Other' fallback is turned off.",
                        ruleExplanation,
                        matchedRuleName,
                        matchedRuleId));
                    continue;
                }

                var destFolderFull = Path.Combine(normalizedRoot, match.DestinationFolderName);
                var candidateDestFull = Path.Combine(destFolderFull, file.Name);

                if (string.Equals(sourceFullPath, candidateDestFull, PathSafetyGuard.PathComparison))
                {
                    previewItems.Add(new FilePreviewItem
                    {
                        FileName = file.Name,
                        Extension = string.IsNullOrEmpty(extension) ? "(no ext)" : extension,
                        SourceFullPath = sourceFullPath,
                        SourceRelativePath = relativeSource,
                        CategoryName = match.CategoryName,
                        BadgeKey = match.BadgeKey,
                        DestinationFolderName = match.DestinationFolderName,
                        DestinationFolderFullPath = destFolderFull,
                        PlannedDestinationFullPath = sourceFullPath,
                        PlannedDestinationRelativePath = relativeSource,
                        SizeBytes = fileLength,
                        LastModifiedUtc = lastWriteUtc,
                        PlannedAction = PlannedActionType.SkipAlreadyInCategoryFolder,
                        HasCollision = false,
                        StatusExplanation = "Already inside its target category folder.",
                        MatchedRuleId = matchedRuleId,
                        MatchedRuleName = matchedRuleName,
                        RuleExplanation = ruleExplanation ?? string.Empty
                    });
                    continue;
                }

                var diskCollision = File.Exists(candidateDestFull) || Directory.Exists(candidateDestFull);
                var batchCollision = reservedDestinations.Contains(candidateDestFull);
                var hasCollision = diskCollision || batchCollision;

                PlannedActionType plannedAction;
                string finalDestFull;
                string explanation;

                if (!hasCollision)
                {
                    finalDestFull = candidateDestFull;
                    reservedDestinations.Add(finalDestFull);
                    plannedAction = options.OperationMode == OperationMode.Move
                        ? PlannedActionType.Move
                        : PlannedActionType.Copy;
                    explanation = options.OperationMode == OperationMode.Move
                        ? $"Will move into '{match.DestinationFolderName}'."
                        : $"Will copy into '{match.DestinationFolderName}'."
                        + (string.IsNullOrWhiteSpace(ruleExplanation) ? "" : $" ({ruleExplanation})");
                }
                else
                {
                    switch (options.CollisionPolicy)
                    {
                        case CollisionPolicy.Skip:
                            finalDestFull = candidateDestFull;
                            plannedAction = PlannedActionType.SkipCollision;
                            explanation = $"A file named '{file.Name}' already exists in '{match.DestinationFolderName}'; will skip safely.";
                            break;

                        case CollisionPolicy.Rename:
                            finalDestFull = PathSafetyGuard.ResolveUniqueDestinationPath(
                                destFolderFull,
                                file.Name,
                                reservedDestinations);
                            reservedDestinations.Add(finalDestFull);
                            plannedAction = options.OperationMode == OperationMode.Move
                                ? PlannedActionType.RenameAndMove
                                : PlannedActionType.RenameAndCopy;
                            explanation = $"A file named '{file.Name}' already exists; will save as '{Path.GetFileName(finalDestFull)}'."
                                + (string.IsNullOrWhiteSpace(ruleExplanation) ? "" : $" ({ruleExplanation})");
                            break;

                        case CollisionPolicy.Replace:
                            finalDestFull = candidateDestFull;
                            reservedDestinations.Add(finalDestFull);
                            plannedAction = options.OperationMode == OperationMode.Move
                                ? PlannedActionType.ReplaceAndMove
                                : PlannedActionType.ReplaceAndCopy;
                            explanation = $"Will overwrite existing '{file.Name}' in '{match.DestinationFolderName}' (requires explicit confirmation)."
                                + (string.IsNullOrWhiteSpace(ruleExplanation) ? "" : $" ({ruleExplanation})");
                            break;

                        default:
                            finalDestFull = candidateDestFull;
                            plannedAction = PlannedActionType.SkipCollision;
                            explanation = "Collision skipped.";
                            break;
                    }
                }

                previewItems.Add(new FilePreviewItem
                {
                    FileName = file.Name,
                    Extension = string.IsNullOrEmpty(extension) ? "(no ext)" : extension,
                    SourceFullPath = sourceFullPath,
                    SourceRelativePath = relativeSource,
                    CategoryName = match.CategoryName,
                    BadgeKey = match.BadgeKey,
                    DestinationFolderName = match.DestinationFolderName,
                    DestinationFolderFullPath = destFolderFull,
                    PlannedDestinationFullPath = finalDestFull,
                    PlannedDestinationRelativePath = GetSafeRelativePath(normalizedRoot, finalDestFull),
                    SizeBytes = fileLength,
                    LastModifiedUtc = lastWriteUtc,
                    PlannedAction = plannedAction,
                    HasCollision = hasCollision,
                    StatusExplanation = explanation,
                    MatchedRuleId = matchedRuleId,
                    MatchedRuleName = matchedRuleName,
                    RuleExplanation = ruleExplanation ?? string.Empty
                });
            }

            if (options.DetectDuplicates && previewItems.Count > 1)
            {
                await DuplicateDetector.PopulateDuplicateMetadataAsync(
                    previewItems,
                    normalizedRoot,
                    issues,
                    progress,
                    cancellationToken).ConfigureAwait(false);
            }

            var breakdown = previewItems
                .Where(i => i.WillChangeDisk)
                .GroupBy(i => new { i.CategoryName, i.BadgeKey, i.DestinationFolderName })
                .Select(g => new CategorySummaryItem(
                    g.Key.CategoryName,
                    g.Key.BadgeKey,
                    g.Key.DestinationFolderName,
                    g.Count(),
                    g.Sum(x => x.SizeBytes)))
                .OrderByDescending(c => c.FileCount)
                .ThenBy(c => c.CategoryName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            progress?.Report(new ScanProgress("Preview ready", previewItems.Count));

            return new OrganizationPlan
            {
                SourceFolderPath = normalizedRoot,
                DestinationRootPath = normalizedRoot,
                Options = options,
                Items = previewItems,
                ScanIssues = issues,
                CategoryBreakdown = breakdown,
                ExcludedDestinationFoldersCount = excludedDestinationFoldersCount
            };
        }, cancellationToken).ConfigureAwait(false);
    }

    private static string? GetFilterSkipExplanation(
        ScanOptions options,
        long fileLength,
        DateTime lastWriteUtc)
    {
        if (options.MinimumFileAgeMinutes > 0 &&
            lastWriteUtc > DateTime.UtcNow.AddMinutes(-options.MinimumFileAgeMinutes))
        {
            return $"Recently modified file left untouched for at least {options.MinimumFileAgeMinutes} minute(s), so downloads or files still being written are not moved.";
        }

        if (options.FilterMinSizeBytes is { } minSize && fileLength < minSize)
        {
            return "File is smaller than this profile's minimum size filter.";
        }

        if (options.FilterMaxSizeBytes is { } maxSize && fileLength > maxSize)
        {
            return "File is larger than this profile's maximum size filter.";
        }

        if (options.FilterModifiedWithinDays is { } withinDays &&
            lastWriteUtc < DateTime.UtcNow.AddDays(-Math.Max(0, withinDays)))
        {
            return "File is older than this profile's modified-date filter.";
        }

        return null;
    }

    private static ClassificationMatch? ClassifyFile(
        string fileName,
        string extension,
        long fileLength,
        DateTime lastWriteUtc,
        IReadOnlyList<AdvancedOrganizationRule> advancedRules,
        IReadOnlyList<CategoryRule> categoryRules,
        bool organizeUnmatchedToOther,
        out string? ruleExplanation,
        out string matchedRuleName,
        out string? matchedRuleId)
    {
        ruleExplanation = null;
        matchedRuleName = string.Empty;
        matchedRuleId = null;

        var context = new FileRuleEvaluationContext(
            fileName,
            extension,
            fileLength,
            lastWriteUtc,
            string.Empty,
            DateTime.UtcNow);

        if (advancedRules.Count > 0)
        {
            var eval = RuleEngine.Evaluate(context, advancedRules, organizeUnmatchedToOther);
            if (eval is not null)
            {
                ruleExplanation = eval.Explanation;
                matchedRuleName = eval.CategoryName;
                matchedRuleId = eval.RuleId;
                return new ClassificationMatch(
                    eval.CategoryName,
                    eval.DestinationFolderName,
                    eval.BadgeKey,
                    eval.IsFallbackRule);
            }

            return null;
        }

        var categoryMatch = FileClassifier.Classify(fileName, categoryRules, organizeUnmatchedToOther);
        if (categoryMatch is not null)
        {
            matchedRuleName = categoryMatch.CategoryName;
            ruleExplanation = $"Category rule '{categoryMatch.CategoryName}' matched extension '{extension}'. Returned via legacy CategoryRule path.";
        }

        return categoryMatch;
    }

    private static HashSet<string> BuildDestinationFolderSet(
        string normalizedRoot,
        IReadOnlyList<CategoryRule> categoryRules,
        IReadOnlyList<AdvancedOrganizationRule> advancedRules)
    {
        var set = new HashSet<string>(PathSafetyGuard.PathComparer);

        foreach (var rule in categoryRules)
        {
            if (RuleValidator.ValidateFolderName(rule.DestinationFolderName) is null)
            {
                var fullDest = PathSafetyGuard.NormalizeDirectoryPath(
                    Path.Combine(normalizedRoot, rule.DestinationFolderName.Trim()));
                set.Add(fullDest);
            }
        }

        foreach (var rule in advancedRules)
        {
            if (RuleValidator.ValidateFolderName(rule.DestinationFolderName) is null)
            {
                var fullDest = PathSafetyGuard.NormalizeDirectoryPath(
                    Path.Combine(normalizedRoot, rule.DestinationFolderName.Trim()));
                set.Add(fullDest);
            }
        }

        return set;
    }

    private static bool IsHiddenOrSystem(FileSystemInfo info)
    {
        try
        {
            var attrs = info.Attributes;
            return (attrs & FileAttributes.Hidden) != 0 || (attrs & FileAttributes.System) != 0;
        }
        catch
        {
            return false;
        }
    }

    private static ScanIssueKind MapIssueKind(Exception ex)
    {
        return ex switch
        {
            UnauthorizedAccessException => ScanIssueKind.AccessDenied,
            PathTooLongException => ScanIssueKind.PathTooLong,
            _ => ScanIssueKind.FileLockedOrInaccessible
        };
    }

    private static string GetSafeRelativePath(string rootPath, string fullPath)
    {
        try
        {
            return Path.GetRelativePath(rootPath, fullPath);
        }
        catch
        {
            return Path.GetFileName(fullPath);
        }
    }

    private static FilePreviewItem CreateSkippedItem(
        string fileName,
        string extension,
        string sourceFullPath,
        string sourceRelativePath,
        long sizeBytes,
        DateTime lastModifiedUtc,
        PlannedActionType action,
        string explanation,
        string? ruleExplanation,
        string matchedRuleName,
        string? matchedRuleId)
    {
        return new FilePreviewItem
        {
            FileName = fileName,
            Extension = string.IsNullOrEmpty(extension) ? "(no ext)" : extension,
            SourceFullPath = sourceFullPath,
            SourceRelativePath = sourceRelativePath,
            CategoryName = "Skipped",
            BadgeKey = "Other",
            DestinationFolderName = "—",
            DestinationFolderFullPath = string.Empty,
            PlannedDestinationFullPath = string.Empty,
            PlannedDestinationRelativePath = "Unchanged",
            SizeBytes = sizeBytes,
            LastModifiedUtc = lastModifiedUtc,
            PlannedAction = action,
            HasCollision = false,
            StatusExplanation = explanation,
            MatchedRuleId = matchedRuleId,
            MatchedRuleName = matchedRuleName,
            RuleExplanation = ruleExplanation ?? string.Empty
        };
    }
}
