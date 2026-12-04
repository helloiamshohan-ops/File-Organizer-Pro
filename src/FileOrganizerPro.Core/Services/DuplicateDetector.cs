using System.Security.Cryptography;
using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public static class DuplicateDetector
{
    public static async Task PopulateDuplicateMetadataAsync(
        IReadOnlyList<FilePreviewItem> items,
        string normalizedSourceRoot,
        List<ScanIssue> issues,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var candidatesBySize = items
            .Where(i => i.PlannedAction is not PlannedActionType.SkipSymbolicLink
                and not PlannedActionType.SkipProtectedAppFile)
            .GroupBy(i => i.SizeBytes)
            .Where(g => g.Count() >= 2)
            .ToList();

        if (candidatesBySize.Count == 0)
        {
            return;
        }

        var hashedCount = 0;
        var hashBuckets = new Dictionary<string, List<FilePreviewItem>>(StringComparer.OrdinalIgnoreCase);

        foreach (var sizeGroup in candidatesBySize)
        {
            foreach (var item in sizeGroup)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    var hash = await ComputeSha256HexAsync(item.SourceFullPath, cancellationToken).ConfigureAwait(false);
                    item.Sha256Hash = hash;
                    hashedCount++;

                    progress?.Report(new ScanProgress(
                        "Checking exact duplicates (SHA-256)...",
                        hashedCount,
                        item.SourceRelativePath));

                    if (!hashBuckets.TryGetValue(hash, out var bucket))
                    {
                        bucket = [];
                        hashBuckets[hash] = bucket;
                    }

                    bucket.Add(item);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    var classified = ErrorClassifier.Classify(ex);
                    issues.Add(new ScanIssue(
                        item.SourceFullPath,
                        item.SourceRelativePath,
                        ex is UnauthorizedAccessException
                            ? ScanIssueKind.AccessDenied
                            : ScanIssueKind.FileLockedOrInaccessible,
                        $"Could not read file for duplicate check: {classified.FriendlyMessage}",
                        classified.RecoveryGuidance));
                }
            }
        }

        var groupNumber = 1;
        foreach (var (_, bucket) in hashBuckets.Where(kvp => kvp.Value.Count >= 2))
        {
            var ordered = bucket
                .OrderBy(i => i.SourceRelativePath, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var primaryPath = ordered[0].SourceRelativePath;
            foreach (var duplicateItem in ordered)
            {
                duplicateItem.IsExactDuplicate = true;
                duplicateItem.DuplicateGroupId = groupNumber;
                duplicateItem.DuplicateCountInGroup = ordered.Count;
                duplicateItem.DuplicatePrimaryRelativePath = primaryPath;
            }

            groupNumber++;
        }
    }

    public static async Task<string> ComputeSha256HexAsync(string filePath, CancellationToken cancellationToken = default)
    {
        await using var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            bufferSize: 65_536,
            useAsync: true);

        var hashBytes = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(hashBytes);
    }
}
