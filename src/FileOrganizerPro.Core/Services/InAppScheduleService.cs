using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public sealed class ScheduleStatus
{
    public bool IsEnabled { get; init; }
    public bool IsInQuietHours { get; init; }
    public DateTime? NextRunUtc { get; init; }
    public DateTime? LastRunUtc { get; init; }
    public string StatusMessage { get; init; } = string.Empty;
}

public sealed class InAppScheduleService
{
    private readonly System.Threading.Timer? _timer;
    private readonly FolderWatchService _watchService;
    private readonly OrganizationPlanner _planner;
    private readonly OrganizationExecutor _executor;
    private readonly OperationJournalService _journalService;
    private InAppScheduleConfig _config;
    private DateTime? _nextRunUtc;
    private bool _isDisposed;

    public InAppScheduleService(
        FolderWatchService watchService,
        OrganizationPlanner planner,
        OrganizationExecutor executor,
        OperationJournalService journalService,
        InAppScheduleConfig config)
    {
        _watchService = watchService ?? throw new ArgumentNullException(nameof(watchService));
        _planner = planner ?? throw new ArgumentNullException(nameof(planner));
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
        _journalService = journalService ?? throw new ArgumentNullException(nameof(journalService));
        _config = config ?? new InAppScheduleConfig();

        if (_config.IsEnabled)
        {
            _timer = new System.Threading.Timer(
                _ => _ = ExecuteScheduledCheckAsync().SafeFireAndForget(),
                null,
                TimeSpan.FromMinutes(_config.IntervalMinutes),
                TimeSpan.FromMinutes(_config.IntervalMinutes));
        }
        else
        {
            _timer = null;
        }

        _nextRunUtc = _config.IsEnabled ? DateTime.UtcNow.AddMinutes(_config.IntervalMinutes) : null;
    }

    public void UpdateConfig(InAppScheduleConfig config)
    {
        _config = config ?? new InAppScheduleConfig();
        _nextRunUtc = _config.IsEnabled ? DateTime.UtcNow.AddMinutes(_config.IntervalMinutes) : null;
    }

    public ScheduleStatus GetStatus()
    {
        var now = DateTime.UtcNow;
        var inQuietHours = IsWithinQuietHours(now);

        var message = !_config.IsEnabled
            ? "Scheduler is disabled. No automatic checks will run."
            : inQuietHours
                ? $"Scheduler is in quiet hours ({_config.QuietHoursStartHour}:00–{_config.QuietHoursEndHour}:00 local). Next check after quiet hours end."
                : $"Next scheduled check in {MinutesUntilNextRun(now)} minute(s).";

        return new ScheduleStatus
        {
            IsEnabled = _config.IsEnabled,
            IsInQuietHours = inQuietHours,
            NextRunUtc = _nextRunUtc,
            LastRunUtc = _config.LastRunUtc,
            StatusMessage = message
        };
    }

    public async Task ExecuteScheduledCheckAsync(CancellationToken cancellationToken = default)
    {
        if (!_config.IsEnabled)
        {
            return;
        }

        var now = DateTime.UtcNow;

        if (IsWithinQuietHours(now))
        {
            _nextRunUtc = now.AddMinutes(_config.IntervalMinutes);
            return;
        }

        if (string.IsNullOrWhiteSpace(_config.FolderPath) || !Directory.Exists(_config.FolderPath))
        {
            _nextRunUtc = now.AddMinutes(_config.IntervalMinutes);
            return;
        }

        try
        {
            _config.LastRunUtc = now;

            var scanOptions = new ScanOptions
            {
                SourceFolderPath = _config.FolderPath,
                IncludeSubfolders = false,
                OperationMode = OperationMode.Move,
                CollisionPolicy = CollisionPolicy.Rename,
                DetectDuplicates = false,
                OrganizeUnmatchedToOther = true,
                SkipHiddenAndSystemFiles = true,
                CategoryRules = [],
                AdvancedRules = [],
                ProtectedAppDataPath = null
            };

            var plan = await _planner.BuildPreviewPlanAsync(scanOptions, null, cancellationToken)
                .ConfigureAwait(false);

            if (plan.ActionableCount > 0 && _config.ActionMode == ScheduleActionMode.QueueForReviewOnly)
            {
                // Just queue for review, never auto-move
                // The scheduler notes this activity but does not execute moves
                await _journalService.RecordActivityAsync(new ActivityLogEvent
                {
                    Kind = ActivityEventKind.ScheduleEvent,
                    Title = $"Scheduled check found {plan.ActionableCount} file(s)",
                    Summary = $"Files detected in '{Path.GetFileName(_config.FolderPath)}' but were queued for review only. No files were moved automatically.",
                    FolderPath = _config.FolderPath,
                    AffectedCount = plan.ActionableCount,
                    RelatedOperationId = null
                }, cancellationToken).ConfigureAwait(false);
            }

            _nextRunUtc = now.AddMinutes(_config.IntervalMinutes);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            var classified = ErrorClassifier.Classify(ex);
            await _journalService.RecordActivityAsync(new ActivityLogEvent
            {
                Kind = ActivityEventKind.ScheduleEvent,
                Title = "Scheduled check encountered an issue",
                Summary = classified.FriendlyMessage,
                FolderPath = _config.FolderPath ?? string.Empty
            }, cancellationToken).ConfigureAwait(false);

            _nextRunUtc = now.AddMinutes(_config.IntervalMinutes);
        }
    }

    private bool IsWithinQuietHours(DateTime nowUtc)
    {
        // Quiet hours are evaluated in local time
        var local = nowUtc.ToLocalTime();
        var hour = local.Hour;

        var start = _config.QuietHoursStartHour;
        var end = _config.QuietHoursEndHour;

        if (start < end)
        {
            // Normal range, e.g. 22:00 to 07:00 doesn't apply here since start < end means same-day
            return hour >= start && hour < end;
        }

        // Overnight range, e.g. 22:00 to 07:00
        return hour >= start || hour < end;
    }

    private int MinutesUntilNextRun(DateTime nowUtc)
    {
        return _config.IntervalMinutes;
    }

    public void Dispose()
    {
        if (_isDisposed)
            return;

        _timer?.Dispose();
        _isDisposed = true;
    }
}

// Helper to fire-and-forget async tasks without compiler warnings
internal static class AsyncHelper
{
    public static async Task SafeFireAndForget(this Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch
        {
            // Swallow exceptions from fire-and-forget scheduled tasks
        }
    }
}
