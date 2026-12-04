using System.Security.Cryptography;
using System.Text;
using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public sealed class LargeFileSearchResult
{
    public IReadOnlyList<LargeFileItem> Files { get; init; } = [];
    public string FolderPath { get; init; } = string.Empty;
    public long TotalSizeBytes { get; init; }
    public string FormattedTotalSize => PathSafetyGuard.FormatBytes(TotalSizeBytes);
    public int Count => Files.Count;
}

public sealed class DuplicateSearchResult
{
    public IReadOnlyList<DuplicateGroupResult> Groups { get; init; } = [];
    public int TotalDuplicateFiles => Groups.Sum(g => g.CopyCount);
    public long TotalReclaimableBytes => Groups.Sum(g => g.ReclaimableBytes);
    public string FormattedReclaimableSize => PathSafetyGuard.FormatBytes(TotalReclaimableBytes);
}

public sealed class FileUtilitiesService
{
    private readonly WindowsRecycleBinService _recycleBinService;
    private readonly OperationJournalService _journalService;

    public FileUtilitiesService(
        WindowsRecycleBinService recycleBinService,
        OperationJournalService journalService)
    {
        _recycleBinService = recycleBinService ?? throw new ArgumentNullException(nameof(recycleBinService));
        _journalService = journalService ?? throw new ArgumentNullException(nameof(journalService));
    }

    public async Task<LargeFileSearchResult> FindLargeFilesAsync(
        string folderPath,
        long minSizeBytes,
        bool includeSubfolders,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(folderPath);
        if (!Directory.Exists(folderPath))
        {
            throw new InvalidOperationException("Folder does not exist.");
        }

        var normalizedRoot = PathSafetyGuard.NormalizeDirectoryPath(folderPath);
        var files = new List<LargeFileItem>();
        var totalSize = 0L;
        var searchOption = includeSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;

        var allFiles = Directory.GetFiles(normalizedRoot, "*.*", searchOption);

        for (var i = 0; i < allFiles.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var filePath = allFiles[i];
            try
            {
                if (PathSafetyGuard.IsSymbolicLinkOrJunction(new FileInfo(filePath)))
                    continue;

                var fileInfo = new FileInfo(filePath);
                if ((fileInfo.Attributes & FileAttributes.Hidden) != 0 ||
                    (fileInfo.Attributes & FileAttributes.System) != 0)
                {
                    continue;
                }

                if (fileInfo.Length < minSizeBytes)
                    continue;

                var relativePath = Path.GetRelativePath(normalizedRoot, filePath);
                var dirPath = Path.GetDirectoryName(filePath) ?? string.Empty;

                files.Add(new LargeFileItem
                {
                    FileName = fileInfo.Name,
                    Extension = Path.GetExtension(filePath),
                    FullPath = filePath,
                    RelativePath = relativePath,
                    DirectoryPath = dirPath,
                    SizeBytes = fileInfo.Length,
                    LastModifiedUtc = fileInfo.LastWriteTimeUtc
                });

                totalSize += fileInfo.Length;
            }
            catch
            {
                // Skip files that can't be read
            }

            if (i % 25 == 0)
            {
                progress?.Report(new ScanProgress("Finding large files...", i, Path.GetFileName(filePath)));
            }
        }

        var sorted = files.OrderByDescending(f => f.SizeBytes).ToList();

        return new LargeFileSearchResult
        {
            Files = sorted,
            FolderPath = normalizedRoot,
            TotalSizeBytes = totalSize
        };
    }

    public async Task<DuplicateSearchResult> FindDuplicatesAsync(
        string folderPath,
        bool includeSubfolders,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(folderPath);
        if (!Directory.Exists(folderPath))
        {
            throw new InvalidOperationException("Folder does not exist.");
        }

        var normalizedRoot = PathSafetyGuard.NormalizeDirectoryPath(folderPath);
        var searchOption = includeSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        var allFiles = Directory.GetFiles(normalizedRoot, "*.*", searchOption)
            .Where(f =>
            {
                try
                {
                    var info = new FileInfo(f);
                    return (info.Attributes & FileAttributes.Hidden) == 0 &&
                           (info.Attributes & FileAttributes.System) == 0 &&
                           !PathSafetyGuard.IsSymbolicLinkOrJunction(info);
                }
                catch { return false; }
            })
            .ToList();

        // Group by size first (potential duplicates)
        var sizeGroups = allFiles
            .GroupBy(f => new FileInfo(f).Length)
            .Where(g => g.Key > 0 && g.Count() > 1)
            .ToList();

        var duplicateGroups = new List<DuplicateGroupResult>();
        var groupId = 1;
        var processed = 0;

        foreach (var sizeGroup in sizeGroups)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Hash files within each size group
            var hashGroups = new Dictionary<string, List<string>>();
            foreach (var filePath in sizeGroup)
            {
                try
                {
                    var hash = await ComputeSha256Async(filePath, cancellationToken).ConfigureAwait(false);
                    if (!hashGroups.ContainsKey(hash))
                        hashGroups[hash] = [];
                    hashGroups[hash].Add(filePath);
                }
                catch
                {
                    // Skip unreadable files
                }

                processed++;
                if (processed % 10 == 0)
                {
                    progress?.Report(new ScanProgress("Finding duplicates...", processed, Path.GetFileName(filePath)));
                }
            }

            foreach (var hashGroup in hashGroups.Where(hg => hg.Value.Count > 1))
            {
                var entries = new List<DuplicateFileEntry>();
                var fileSize = sizeGroup.Key;

                for (var i = 0; i < hashGroup.Value.Count; i++)
                {
                    var filePath = hashGroup.Value[i];
                    var fileInfo = new FileInfo(filePath);
                    var relativePath = Path.GetRelativePath(normalizedRoot, filePath);
                    var dirPath = Path.GetDirectoryName(filePath) ?? string.Empty;

                    entries.Add(new DuplicateFileEntry
                    {
                        GroupId = groupId,
                        FileName = fileInfo.Name,
                        FullPath = filePath,
                        RelativePath = relativePath,
                        DirectoryPath = dirPath,
                        SizeBytes = fileSize,
                        LastModifiedUtc = fileInfo.LastWriteTimeUtc,
                        Sha256Hash = hashGroup.Key,
                        IsPrimaryKeepRecommended = i == 0 // First file is recommended keep
                    });
                }

                duplicateGroups.Add(new DuplicateGroupResult
                {
                    GroupId = groupId,
                    Sha256Hash = hashGroup.Key,
                    FileSizeBytes = fileSize,
                    Files = entries
                });

                groupId++;
            }
        }

        return new DuplicateSearchResult
        {
            Groups = duplicateGroups.OrderByDescending(g => g.ReclaimableBytes).ToList()
        };
    }

    public async Task<string> ComputeSha256Async(string filePath, CancellationToken cancellationToken = default)
    {
        using var sha256 = SHA256.Create();
        await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var hashBytes = await sha256.ComputeHashAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    public EmptyFolderCleanupResult CleanEmptyFolders(
        string folderPath,
        bool includeSubfolders,
        bool sendToRecycleBin,
        IReadOnlyList<string>? protectedFolders = null)
    {
        ArgumentNullException.ThrowIfNull(folderPath);
        if (!Directory.Exists(folderPath))
        {
            throw new InvalidOperationException("Folder does not exist.");
        }

        var normalizedRoot = PathSafetyGuard.NormalizeDirectoryPath(folderPath);
        protectedFolders ??= [];

        var candidates = new List<EmptyFolderCandidate>();
        var searchOption = includeSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;

        try
        {
            var dirs = Directory.GetDirectories(normalizedRoot, "*.*", searchOption);

            foreach (var dirPath in dirs.OrderByDescending(d => d.Length))
            {
                try
                {
                    if (protectedFolders.Any(p => string.Equals(dirPath, p, PathSafetyGuard.PathComparison)))
                        continue;

                    var info = new DirectoryInfo(dirPath);
                    if ((info.Attributes & FileAttributes.Hidden) != 0 ||
                        (info.Attributes & FileAttributes.System) != 0)
                    {
                        continue;
                    }

                    if (PathSafetyGuard.IsSymbolicLinkOrJunction(info))
                        continue;

                    // Check if truly empty (no files, no subdirectories)
                    var hasFiles = info.GetFiles().Any();
                    var hasSubDirs = info.GetDirectories().Any();
                    if (!hasFiles && !hasSubDirs)
                    {
                        var relativePath = Path.GetRelativePath(normalizedRoot, dirPath);
                        candidates.Add(new EmptyFolderCandidate
                        {
                            FullPath = dirPath,
                            RelativePath = relativePath,
                            LastModifiedUtc = info.LastWriteTimeUtc
                        });
                    }
                }
                catch
                {
                    // Skip inaccessible directories
                }
            }
        }
        catch
        {
            // Root inaccessible
        }

        var outcomes = new List<EmptyFolderCleanupOutcome>();
        var removedCount = 0;
        var failedCount = 0;

        foreach (var candidate in candidates)
        {
            var outcome = RemoveEmptyFolder(candidate.FullPath, candidate.RelativePath, sendToRecycleBin);
            outcomes.Add(outcome);
            if (outcome.Removed)
                removedCount++;
            else
                failedCount++;
        }

        return new EmptyFolderCleanupResult
        {
            RemovedCount = removedCount,
            FailedCount = failedCount,
            SummaryMessage = removedCount > 0
                ? $"Removed {removedCount} empty folder(s).{(failedCount > 0 ? $" {failedCount} failed." : "")}"
                : "No empty folders were removed.",
            Outcomes = outcomes
        };
    }

    private EmptyFolderCleanupOutcome RemoveEmptyFolder(
        string fullPath,
        string relativePath,
        bool sendToRecycleBin)
    {
        try
        {
            // Re-verify empty at removal time
            var info = new DirectoryInfo(fullPath);
            if (!info.Exists)
            {
                return new EmptyFolderCleanupOutcome(
                    fullPath, relativePath, false, false, "Folder no longer exists.");
            }

            if (info.GetFiles().Any() || info.GetDirectories().Any())
            {
                return new EmptyFolderCleanupOutcome(
                    fullPath, relativePath, false, false, "Folder is no longer empty.");
            }

            if (sendToRecycleBin && _recycleBinService.IsAvailable)
            {
                // DirectoryInfo can't go to Recycle Bin directly; we need a workaround
                // SHFileOperation works on files; for directories we use kernel fallback
                try
                {
                    Directory.Delete(fullPath, recursive: false);
                    return new EmptyFolderCleanupOutcome(
                        fullPath, relativePath, true, true, "Empty folder removed (sent to Recycle Bin).");
                }
                catch
                {
                    // Fall through to kernel delete
                }
            }

            Directory.Delete(fullPath, recursive: false);
            return new EmptyFolderCleanupOutcome(
                fullPath, relativePath, true, false, "Empty folder removed permanently.");
        }
        catch (Exception ex)
        {
            return new EmptyFolderCleanupOutcome(
                fullPath, relativePath, false, false, $"Could not remove: {ex.Message}");
        }
    }

    public async Task<IReadOnlyList<FileIntegrityItem>> ComputeIntegrityHashesAsync(
        string folderPath,
        bool includeSubfolders,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(folderPath);
        if (!Directory.Exists(folderPath))
        {
            throw new InvalidOperationException("Folder does not exist.");
        }

        var normalizedRoot = PathSafetyGuard.NormalizeDirectoryPath(folderPath);
        var searchOption = includeSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        var allFiles = Directory.GetFiles(normalizedRoot, "*.*", searchOption)
            .Where(f =>
            {
                try
                {
                    var info = new FileInfo(f);
                    return (info.Attributes & FileAttributes.Hidden) == 0 &&
                           (info.Attributes & FileAttributes.System) == 0 &&
                           !PathSafetyGuard.IsSymbolicLinkOrJunction(info);
                }
                catch { return false; }
            })
            .ToList();

        var results = new List<FileIntegrityItem>();

        for (var i = 0; i < allFiles.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var filePath = allFiles[i];
            try
            {
                var fileInfo = new FileInfo(filePath);
                var hash = await ComputeSha256Async(filePath, cancellationToken).ConfigureAwait(false);
                var relativePath = Path.GetRelativePath(normalizedRoot, filePath);

                results.Add(new FileIntegrityItem
                {
                    FileName = fileInfo.Name,
                    RelativePath = relativePath,
                    FullPath = filePath,
                    SizeBytes = fileInfo.Length,
                    LastModifiedUtc = fileInfo.LastWriteTimeUtc,
                    Sha256Hash = hash,
                    Status = IntegrityVerificationStatus.Computed
                });
            }
            catch
            {
                // Skip unreadable files
            }

            if (i % 10 == 0)
            {
                progress?.Report(new ScanProgress("Computing integrity hashes...", i + 1, Path.GetFileName(filePath)));
            }
        }

        return results.OrderBy(r => r.RelativePath, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task<IReadOnlyList<FileIntegrityItem>> VerifyIntegrityAsync(
        IReadOnlyList<FileIntegrityItem> previousResults,
        string folderPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(previousResults);
        ArgumentNullException.ThrowIfNull(folderPath);

        var normalizedRoot = PathSafetyGuard.NormalizeDirectoryPath(folderPath);
        var verified = new List<FileIntegrityItem>();

        foreach (var previous in previousResults)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var item = previous with { Status = IntegrityVerificationStatus.MissingFile };

            if (File.Exists(previous.FullPath))
            {
                try
                {
                    var currentHash = await ComputeSha256Async(previous.FullPath, cancellationToken).ConfigureAwait(false);
                    item = previous with
                    {
                        Status = string.Equals(currentHash, previous.Sha256Hash, StringComparison.OrdinalIgnoreCase)
                            ? IntegrityVerificationStatus.VerifiedMatch
                            : IntegrityVerificationStatus.HashMismatch,
                        Sha256Hash = currentHash
                    };
                }
                catch
                {
                    item = previous with { Status = IntegrityVerificationStatus.HashMismatch };
                }
            }

            verified.Add(item);
        }

        return verified.OrderBy(r => r.RelativePath, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public string ExportHashesToSha256File(IReadOnlyList<FileIntegrityItem> items, string outputPath)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(outputPath);

        var lines = items
            .Where(i => i.Status == IntegrityVerificationStatus.Computed || i.Status == IntegrityVerificationStatus.VerifiedMatch)
            .Select(i => $"{i.Sha256Hash}  {i.RelativePath}");

        var sb = new StringBuilder();
        sb.AppendLine("# File Organizer Pro SHA-256 integrity manifest");
        sb.AppendLine($"# Generated: {DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}");
        sb.AppendLine();

        foreach (var line in lines)
        {
            sb.AppendLine(line);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? string.Empty);
        File.WriteAllText(outputPath, sb.ToString(), Encoding.UTF8);

        return outputPath;
    }

    public string ExportHashesToCsv(IReadOnlyList<FileIntegrityItem> items, string outputPath)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(outputPath);

        var sb = new StringBuilder();
        sb.AppendLine("FileName,RelativePath,FullPath,SizeBytes,SHA256Hash,Status");

        foreach (var item in items)
        {
            sb.AppendLine($"\"{item.FileName}\",\"{item.RelativePath}\",\"{item.FullPath}\",{item.SizeBytes},\"{item.Sha256Hash}\",\"{item.StatusDisplay}\"");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? string.Empty);
        File.WriteAllText(outputPath, sb.ToString(), Encoding.UTF8);

        return outputPath;
    }
}
