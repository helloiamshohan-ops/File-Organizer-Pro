using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public sealed class WatchServiceStatus
{
    public bool IsMonitoring { get; init; }
    public int ActiveWatchCount { get; init; }
    public int QueuedFilesCount { get; init; }
    public bool IsPaused { get; init; }
    public string StatusMessage { get; init; } = string.Empty;
}

public sealed class FolderWatchService : IDisposable
{
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly List<WatchedFileQueueItem> _queue = [];
    private readonly SemaphoreSlim _queueLock = new(1, 1);
    private bool _isPaused;
    private bool _isDisposed;

    public IReadOnlyList<WatchedFileQueueItem> Queue
    {
        get
        {
            _queueLock.Wait();
            try
            {
                return [.. _queue.OrderByDescending(q => q.DetectedAtUtc)];
            }
            finally
            {
                _queueLock.Release();
            }
        }
    }

    public int QueuedCount => Queue.Count;

    public bool IsPaused => _isPaused;

    public void StartWatch(WatchFolderConfig config)
    {
        if (_isDisposed)
            throw new ObjectDisposedException(nameof(FolderWatchService));

        ArgumentNullException.ThrowIfNull(config);
        if (string.IsNullOrWhiteSpace(config.FolderPath) || !Directory.Exists(config.FolderPath))
        {
            throw new InvalidOperationException(
                $"Watch folder does not exist or is not accessible: {config.FolderPath}");
        }

        // Stop existing watcher for this folder first
        StopWatch(config.FolderPath);

        var watcher = new FileSystemWatcher(config.FolderPath)
        {
            IncludeSubdirectories = false,
            EnableRaisingEvents = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.CreationTime | NotifyFilters.LastWrite
        };

        watcher.Created += (sender, e) =>
        {
            if (_isPaused || _isDisposed)
                return;

            Task.Run(async () =>
            {
                try
                {
                    // Small delay to let file system finish writing
                    await Task.Delay(500).ConfigureAwait(false);

                    if (!File.Exists(e.FullPath))
                        return;

                    var fileInfo = new FileInfo(e.FullPath);
                    if ((fileInfo.Attributes & FileAttributes.Hidden) != 0 ||
                        (fileInfo.Attributes & FileAttributes.System) != 0)
                    {
                        return; // Skip hidden/system files by default
                    }

                    var queueItem = new WatchedFileQueueItem
                    {
                        WatchedFolderPath = config.FolderPath,
                        FullFilePath = e.FullPath,
                        FileName = fileInfo.Name,
                        SizeBytes = fileInfo.Length,
                        PlannedCategory = "Pending your review",
                        PlannedRuleExplanation = "File was detected by the watch folder. Review it in the Watch Queue before any action.",
                        WasAutoOrganized = false,
                        StatusNote = config.AutoOrganizeOptIn
                            ? "Queued for auto-organize opt-in review. No file is moved without your explicit confirmation."
                            : "Queued for review only. This file has not been moved, copied, replaced, or deleted."
                    };

                    _queueLock.Wait();
                    try
                    {
                        _queue.Add(queueItem);
                    }
                    finally
                    {
                        _queueLock.Release();
                    }
                }
                catch
                {
                    // Watch errors should never crash the app; silently skip
                }
            });
        };

        _watchers.Add(watcher);
    }

    public void StopWatch(string watchId)
    {
        var watchersToRemove = _watchers
            .Where(w => GetWatchId(w) == watchId)
            .ToList();

        foreach (var watcher in watchersToRemove)
        {
            try
            {
                watcher.EnableRaisingEvents = false;
                watcher.Dispose();
            }
            catch
            {
                // Best effort
            }
            _watchers.Remove(watcher);
        }
    }

    public void StopAllWatches()
    {
        foreach (var watcher in _watchers.ToList())
        {
            try
            {
                watcher.EnableRaisingEvents = false;
                watcher.Dispose();
            }
            catch
            {
                // Best effort
            }
        }
        _watchers.Clear();
    }

    public void Pause()
    {
        _isPaused = true;
    }

    public void Resume()
    {
        _isPaused = false;
    }

    public void ClearQueue()
    {
        _queueLock.Wait();
        try
        {
            _queue.Clear();
        }
        finally
        {
            _queueLock.Release();
        }
    }

    public WatchedFileQueueItem? DequeueItem(string itemId)
    {
        _queueLock.Wait();
        try
        {
            var item = _queue.FirstOrDefault(q => string.Equals(q.Id, itemId, StringComparison.Ordinal));
            if (item is not null)
            {
                _queue.Remove(item);
            }
            return item;
        }
        finally
        {
            _queueLock.Release();
        }
    }

    public WatchServiceStatus GetStatus()
    {
        return new WatchServiceStatus
        {
            IsMonitoring = _watchers.Count > 0,
            ActiveWatchCount = _watchers.Count,
            QueuedFilesCount = _queue.Count,
            IsPaused = _isPaused,
            StatusMessage = _isPaused
                ? "Watching is paused. New files are not being queued until you resume."
                : _watchers.Count > 0
                    ? $"{_watchers.Count} folder(s) being watched. New files go to the review queue by default."
                    : "No folders are currently being watched."
        };
    }

    public void MarkAutoOrganized(string itemId, bool wasAutoOrganized)
    {
        _queueLock.Wait();
        try
        {
            var item = _queue.FirstOrDefault(q => string.Equals(q.Id, itemId, StringComparison.Ordinal));
            if (item is not null)
            {
                // Records are immutable; we note via status note update by creating a new record
                var index = _queue.IndexOf(item);
                if (index >= 0)
                {
                    _queue[index] = item with { WasAutoOrganized = wasAutoOrganized };
                }
            }
        }
        finally
        {
            _queueLock.Release();
        }
    }

    private static string GetWatchId(FileSystemWatcher watcher)
    {
        return watcher.Path ?? string.Empty;
    }

    public void Dispose()
    {
        if (_isDisposed)
            return;

        StopAllWatches();
        _queueLock.Dispose();
        _isDisposed = true;
    }
}
