using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public sealed class ScheduleStatus
{
    public bool IsEnabled { get; init; }
    public bool IsRunning { get; init; }
    public bool IsInQuietHours { get; init; }
    public int FolderCount { get; init; }
    public ScheduleActionMode ActionMode { get; init; }
    public DateTime? NextRunUtc { get; init; }
    public DateTime? LastRunUtc { get; init; }
    public string LastSummary { get; init; } = string.Empty;
    public string StatusMessage { get; init; } = string.Empty;
}

public sealed record ScheduleRunResult(
    bool Ran,
    bool WasAutoOrganize,
    int FolderCount,
    int OrganizedCount,
    int SkippedCount,
    int FailedCount,
    string Summary);

public sealed class InAppScheduleService : IDisposable
{
    private readonly FolderWatchService _watchService;
    private readonly OrganizationPlanner _planner;
    private readonly OrganizationExecutor _executor;
    private readonly OperationJournalService _journalService;
    private readonly SemaphoreSlim _runGate = new(1, 1);

    private InAppScheduleConfig _config;
    private IReadOnlyList<CategoryRule> _categoryRules;
    private IReadOnlyList<AdvancedOrganizationRule> _advancedRules;
    private string? _protectedAppDataPath;
    private System.Threading.Timer? _timer;
    private DateTime? _nextRunUtc;
    private string _lastSummary = string.Empty;
    private bool _isRunning;
    private bool _isDisposed;

    public InAppScheduleService(
        FolderWatchService watchService,
        OrganizationPlanner planner,
        OrganizationExecutor executor,
        OperationJournalService journalService,
        InAppScheduleConfig config,
        IReadOnlyList<CategoryRule>? categoryRules = null,
        IReadOnlyList<AdvancedOrganizationRule>? advancedRules = null,
        string? protectedAppDataPath = null)
    {
        _watchService = watchService ?? throw new ArgumentNullException(nameof(watchService));
        _planner = planner ?? throw new ArgumentNullException(nameof(planner));
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
        _journalService = journalService ?? throw new ArgumentNullException(nameof(journalService));
        _config = Normalize(config ?? new InAppScheduleConfig());
        _categoryRules = categoryRules?.Select(r => r.Clone()).ToList()
            ?? DefaultRulesProvider.CreateDefaultRules();
        _advancedRules = advancedRules?.Select(r => r.Clone()).ToList()
            ?? DefaultRulesProvider.CreateDefaultAdvancedRules();
        _protectedAppDataPath = protectedAppDataPath;
        ConfigureTimer(firstRun: true);
    }

    public event EventHandler<ScheduleRunResult>? RunCompleted;

    public bool IsWatchServicePaused => _watchService.IsPaused;

    public void UpdateConfig(InAppScheduleConfig config) =>
        UpdateConfig(config, _categoryRules, _advancedRules, _protectedAppDataPath);

    public void UpdateConfig(
        InAppScheduleConfig config,
        IReadOnlyList<CategoryRule>? categoryRules,
        IReadOnlyList<AdvancedOrganizationRule>? advancedRules,
        string? protectedAppDataPath)
    {
        _config = Normalize(config ?? new InAppScheduleConfig());
        if (categoryRules is { Count: > 0 })
        {
            _categoryRules = categoryRules.Select(r => r.Clone()).ToList();
        }

        if (advancedRules is not null)
        {
            _advancedRules = advancedRules.Select(r => r.Clone()).ToList();
        }

        _protectedAppDataPath = protectedAppDataPath;
        ConfigureTimer(firstRun: false);
    }

    public ScheduleStatus GetStatus()
    {
        var now = DateTime.UtcNow;
        var inQuietHours = IsWithinQuietHours(now);
        var folderCount = _config.EffectiveFolderPaths.Count;
        var auto = _config.ActionMode == ScheduleActionMode.RunSafeNonOverwritingProfile;

        var message = !_config.IsEnabled
            ? "Automation is disabled. No folders will be organized automatically."
            : folderCount == 0
                ? "Automation is on, but no folders are selected yet."
                : _isRunning
                    ? "Automation is running now. Files are never overwritten."
                    : inQuietHours
                        ? $"Quiet hours are active ({_config.QuietHoursStartHour:00}:00–{_config.QuietHoursEndHour:00}:00). Automation will resume afterwards."
                        : auto
                            ? $"Auto-organize is on for {folderCount} folder(s). Next run in {MinutesUntilNextRun(now)} minute(s)."
                            : $"Review-only checks are on for {folderCount} folder(s). Next check in {MinutesUntilNextRun(now)} minute(s).";

        return new ScheduleStatus
        {
            IsEnabled = _config.IsEnabled,
            IsRunning = _isRunning,
            IsInQuietHours = inQuietHours,
            FolderCount = folderCount,
            ActionMode = _config.ActionMode,
            NextRunUtc = _nextRunUtc,
            LastRunUtc = _config.LastRunUtc,
            LastSummary = _lastSummary,
            StatusMessage = message
        };
    }

    public async Task<ScheduleRunResult> ExecuteScheduledCheckAsync(
        CancellationToken cancellationToken = default) =>
        await ExecuteAsync(force: false, cancellationToken).ConfigureAwait(false);

    public async Task<ScheduleRunResult> RunNowAsync(
        CancellationToken cancellationToken = default) =>
        await ExecuteAsync(force: true, cancellationToken).ConfigureAwait(false);

    private async Task<ScheduleRunResult> ExecuteAsync(
        bool force,
        CancellationToken cancellationToken)
    {
        var auto = _config.ActionMode == ScheduleActionMode.RunSafeNonOverwritingProfile;

        if (!force && !_config.IsEnabled)
        {
            return NotRun(auto, "Automation is off.");
        }

        if (!force && IsWithinQuietHours(DateTime.UtcNow))
        {
            ScheduleNextRun();
            return NotRun(auto, "Quiet hours are active; automation was postponed.");
        }

        var folders = _config.EffectiveFolderPaths;
        if (folders.Count == 0)
        {
            ScheduleNextRun();
            return NotRun(auto, "No automation folders are selected.");
        }

        if (!await _runGate.WaitAsync(0, cancellationToken).ConfigureAwait(false))
        {
            return NotRun(auto, "Automation is already running.");
        }

        _isRunning = true;
        var organized = 0;
        var skipped = 0;
        var failed = 0;
        var processedFolders = 0;

        try
        {
            _config.LastRunUtc = DateTime.UtcNow;

            foreach (var folderPath in folders)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var validation = PathSafetyGuard.ValidateSourceFolder(
                    folderPath,
                    _protectedAppDataPath);
                if (!validation.IsValid || validation.NormalizedPath is null)
                {
                    failed++;
                    await RecordActivityAsync(
                        "Automation folder skipped",
                        validation.ErrorMessage ?? $"'{folderPath}' is not available.",
                        folderPath,
                        affected: 0,
                        failed: 1,
                        cancellationToken).ConfigureAwait(false);
                    continue;
                }

                try
                {
                    var options = new ScanOptions
                    {
                        SourceFolderPath = validation.NormalizedPath,
                        IncludeSubfolders = _config.IncludeSubfolders,
                        OperationMode = OperationMode.Move,
                        CollisionPolicy = _config.CollisionPolicy == CollisionPolicy.Replace
                            ? CollisionPolicy.Rename
                            : _config.CollisionPolicy,
                        DetectDuplicates = false,
                        OrganizeUnmatchedToOther = _config.OrganizeUnmatchedToOther,
                        SkipHiddenAndSystemFiles = _config.SkipHiddenAndSystemFiles,
                        MinimumFileAgeMinutes = Math.Clamp(_config.MinimumFileAgeMinutes, 0, 10080),
                        CategoryRules = _categoryRules.Select(r => r.Clone()).ToList(),
                        AdvancedRules = _advancedRules.Select(r => r.Clone()).ToList(),
                        ProtectedAppDataPath = _protectedAppDataPath
                    };

                    var plan = await _planner.BuildPreviewPlanAsync(
                        options,
                        progress: null,
                        cancellationToken).ConfigureAwait(false);
                    processedFolders++;

                    if (!auto)
                    {
                        skipped += plan.ActionableCount;
                        if (plan.ActionableCount > 0)
                        {
                            await RecordActivityAsync(
                                $"Scheduled check found {plan.ActionableCount} file(s)",
                                $"Files in '{Path.GetFileName(validation.NormalizedPath)}' are ready for review. No files were moved automatically.",
                                validation.NormalizedPath,
                                plan.ActionableCount,
                                failed: 0,
                                cancellationToken).ConfigureAwait(false);
                        }

                        continue;
                    }

                    if (plan.ActionableCount == 0)
                    {
                        skipped += plan.SkippedCount;
                        continue;
                    }

                    var entry = await _executor.ExecuteAsync(
                        new ExecutionRequest
                        {
                            Plan = plan,
                            ExplicitReplaceConfirmationGranted = false
                        },
                        progress: null,
                        cancellationToken).ConfigureAwait(false);

                    var succeeded = entry.Records.Count(
                        r => r.Outcome == ExecutionOutcomeStatus.Succeeded);
                    var entrySkipped = entry.Records.Count(
                        r => r.Outcome == ExecutionOutcomeStatus.Skipped);
                    var entryFailed = entry.Records.Count(
                        r => r.Outcome == ExecutionOutcomeStatus.Failed);

                    organized += succeeded;
                    skipped += entrySkipped;
                    failed += entryFailed;

                    await RecordActivityAsync(
                        $"Auto-organized {succeeded} file(s)",
                        entry.SummaryMessage
                            ?? $"{succeeded} organized, {entrySkipped} skipped, {entryFailed} failed in '{Path.GetFileName(validation.NormalizedPath)}'.",
                        validation.NormalizedPath,
                        succeeded,
                        entryFailed,
                        cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    failed++;
                    var classified = ErrorClassifier.Classify(ex);
                    await RecordActivityAsync(
                        "Automation encountered an issue",
                        classified.FriendlyMessage,
                        validation.NormalizedPath,
                        affected: 0,
                        failed: 1,
                        cancellationToken).ConfigureAwait(false);
                }
            }

            _lastSummary = auto
                ? $"{processedFolders} folder(s) checked: {organized} organized, {skipped} skipped, {failed} failed."
                : $"{processedFolders} folder(s) checked: {skipped} file(s) ready for review. Nothing was moved.";

            var result = new ScheduleRunResult(
                Ran: true,
                WasAutoOrganize: auto,
                FolderCount: processedFolders,
                OrganizedCount: organized,
                SkippedCount: skipped,
                FailedCount: failed,
                Summary: _lastSummary);

            RunCompleted?.Invoke(this, result);
            return result;
        }
        finally
        {
            _isRunning = false;
            ScheduleNextRun();
            _runGate.Release();
        }
    }

    private ScheduleRunResult NotRun(bool auto, string summary)
    {
        _lastSummary = summary;
        return new ScheduleRunResult(false, auto, 0, 0, 0, 0, summary);
    }

    private async Task RecordActivityAsync(
        string title,
        string summary,
        string folderPath,
        int affected,
        int failed,
        CancellationToken cancellationToken)
    {
        await _journalService.RecordActivityAsync(new ActivityLogEvent
        {
            Kind = ActivityEventKind.ScheduleEvent,
            Title = title,
            Summary = summary,
            FolderPath = folderPath,
            AffectedCount = affected,
            FailedCount = failed
        }, cancellationToken).ConfigureAwait(false);
    }

    private void ConfigureTimer(bool firstRun)
    {
        _timer?.Dispose();
        _timer = null;

        if (_isDisposed || !_config.IsEnabled)
        {
            _nextRunUtc = null;
            return;
        }

        var interval = TimeSpan.FromMinutes(NormalizedIntervalMinutes());
        var dueTime = firstRun && _config.RunOnStartup
            ? TimeSpan.FromSeconds(45)
            : interval;

        _nextRunUtc = DateTime.UtcNow.Add(dueTime);
        _timer = new System.Threading.Timer(
            _ => _ = ExecuteScheduledCheckAsync().SafeFireAndForget(),
            state: null,
            dueTime,
            interval);
    }

    private void ScheduleNextRun()
    {
        if (!_config.IsEnabled || _isDisposed)
        {
            _nextRunUtc = null;
            return;
        }

        var interval = TimeSpan.FromMinutes(NormalizedIntervalMinutes());
        _nextRunUtc = DateTime.UtcNow.Add(interval);
        _timer?.Change(interval, interval);
    }

    private int NormalizedIntervalMinutes() =>
        Math.Clamp(_config.IntervalMinutes, 1, 10080);

    private bool IsWithinQuietHours(DateTime nowUtc)
    {
        if (!_config.UseQuietHours ||
            _config.QuietHoursStartHour == _config.QuietHoursEndHour)
        {
            return false;
        }

        var hour = nowUtc.ToLocalTime().Hour;
        var start = Math.Clamp(_config.QuietHoursStartHour, 0, 23);
        var end = Math.Clamp(_config.QuietHoursEndHour, 0, 23);

        return start < end
            ? hour >= start && hour < end
            : hour >= start || hour < end;
    }

    private int MinutesUntilNextRun(DateTime nowUtc)
    {
        if (_nextRunUtc is null)
        {
            return NormalizedIntervalMinutes();
        }

        return Math.Max(1, (int)Math.Ceiling((_nextRunUtc.Value - nowUtc).TotalMinutes));
    }

    private static InAppScheduleConfig Normalize(InAppScheduleConfig config)
    {
        config.FolderPaths = (config.FolderPaths ?? [])
            .Append(config.FolderPath)
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Select(f => f.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        config.FolderPath = config.FolderPaths.FirstOrDefault() ?? string.Empty;
        config.IntervalMinutes = Math.Clamp(config.IntervalMinutes, 1, 10080);
        config.QuietHoursStartHour = Math.Clamp(config.QuietHoursStartHour, 0, 23);
        config.QuietHoursEndHour = Math.Clamp(config.QuietHoursEndHour, 0, 23);
        config.MinimumFileAgeMinutes = Math.Clamp(config.MinimumFileAgeMinutes, 0, 10080);
        if (config.CollisionPolicy == CollisionPolicy.Replace)
        {
            config.CollisionPolicy = CollisionPolicy.Rename;
        }

        return config;
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _timer?.Dispose();
        _timer = null;
        _nextRunUtc = null;
    }
}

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
            // Scheduled automation reports failures through the activity journal;
            // a timer callback must never crash the tray application.
        }
    }
}
