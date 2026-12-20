using System.Collections.ObjectModel;
using System.IO;
using System.Reflection;
using FileOrganizerPro.App.Infrastructure;
using FileOrganizerPro.App.Services;
using FileOrganizerPro.Core.Models;
using FileOrganizerPro.Core.Services;

namespace FileOrganizerPro.App.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly SettingsService _settingsService;
    private readonly OperationJournalService _journalService;
    private readonly OrganizationPlanner _planner;
    private readonly OrganizationExecutor _executor;
    private readonly UndoService _undoService;
    private readonly LocalDiagnosticLogger _logger;
    private readonly IDialogService _dialogService;
    private readonly ProfileService _profileService;
    private readonly BatchOrganizationService _batchService;
    private readonly FolderWatchService _watchService;
    private readonly InAppScheduleService _scheduleService;
    private readonly FileUtilitiesService _fileUtilitiesService;
    private readonly BulkRenameService _bulkRenameService;
    private readonly WindowsRecycleBinService _recycleBinService;
    private readonly SynchronizationContext? _uiContext;

    private AppSettings _settings = new();
    private NavigationSection _currentSection = NavigationSection.Home;

    private string _selectedFolderPath = string.Empty;
    private string? _folderStatusError;
    private string? _folderStatusGuidance;

    private OperationMode _selectedOperationMode = OperationMode.Move;
    private CollisionPolicy _selectedCollisionPolicy = CollisionPolicy.Rename;
    private bool _includeSubfolders;
    private bool _detectDuplicates;
    private bool _suppressOutdatedFlag;
    private bool _isPreviewOutdated;

    private CancellationTokenSource? _scanCts;
    private bool _isScanning;
    private string _scanStatusMessage = string.Empty;
    private int _scanDiscoveredCount;

    // V2: Profile & Batch
    private bool _isProfilesViewVisible;
    private string _newProfileName = string.Empty;
    private string _newProfileDescription = string.Empty;
    private string? _profileErrorMessage;
    private string? _profileSuccessMessage;
    private bool _isBatchPreviewVisible;
    private BatchPreviewPlan? _batchPreviewPlan;
    private string? _batchStatusMessage;

    // V2: Watch & Schedule
    private bool _isWatchViewVisible;
    private string? _watchStatusMessage;
    private bool _isSchedulerEnabled;
    private int _schedulerIntervalMinutes = 60;
    private bool _schedulerUseQuietHours = true;
    private int _schedulerQuietStartHour = 22;
    private int _schedulerQuietEndHour = 7;
    private ScheduleActionMode _schedulerActionMode = ScheduleActionMode.QueueForReviewOnly;
    private CollisionPolicy _schedulerCollisionPolicy = CollisionPolicy.Rename;
    private bool _schedulerIncludeSubfolders;
    private int _schedulerMinimumFileAgeMinutes = 2;
    private bool _schedulerRunOnStartup = true;
    private bool _schedulerNotifyOnCompletion = true;
    private bool _isAutomationRunning;
    private string? _schedulerStatusMessage;
    private bool _startWithWindows;
    private bool _startMinimizedToTray = true;
    private bool _minimizeToTrayOnClose = true;
    private bool _showTrayNotifications = true;
    private string? _desktopIntegrationStatusMessage;

    // File Utilities / Power Tools
    private bool _isUtilitiesViewVisible;
    private string? _utilityStatusMessage;
    private string _bulkRenamePrefix = string.Empty;
    private string _bulkRenameSuffix = string.Empty;
    private string _bulkRenameFindText = string.Empty;
    private string _bulkRenameReplaceText = string.Empty;
    private string _bulkRenameExtensionFilter = string.Empty;
    private BulkRenameCaseMode _bulkRenameCaseMode = BulkRenameCaseMode.Preserve;
    private BulkRenameNumberingMode _bulkRenameNumberingMode = BulkRenameNumberingMode.None;
    private BulkRenamePlan? _bulkRenamePlan;
    private IReadOnlyList<LargeFileItem> _largeFiles = [];
    private IReadOnlyList<DuplicateFileEntry> _duplicateFiles = [];
    private IReadOnlyList<EmptyFolderCleanupOutcome> _emptyFolderOutcomes = [];
    private IReadOnlyList<FileIntegrityItem> _integrityItems = [];
    private int _largeFileThresholdMb = 10;
    private bool _isUtilityBusy;

    private OrganizationPlan? _currentPlan;
    private IReadOnlyList<FilePreviewItem> _filteredPreviewItems = [];

    private string _searchQuery = string.Empty;
    private string _selectedCategoryFilter = "All";
    private string _selectedExtensionFilter = "All";
    private SizeFilterPreset _selectedSizePreset = SizeFilterPreset.AnySize;
    private DateFilterPreset _selectedDatePreset = DateFilterPreset.AnyTime;
    private PreviewQuickScope _selectedQuickScope = PreviewQuickScope.AllFiles;
    private PreviewSortField _selectedSortField = PreviewSortField.FileName;
    private bool _sortDescending;

    private bool _explicitReplaceConfirmed;
    private CancellationTokenSource? _executionCts;
    private bool _isExecuting;
    private double _executionPercent;
    private int _executionProcessed;
    private int _executionTotal;
    private int _executionSucceeded;
    private int _executionSkipped;
    private int _executionFailed;
    private string _executionCurrentActivity = string.Empty;

    private OperationJournalEntry? _latestJournalEntry;
    private ResultOutcomeFilter _selectedResultFilter = ResultOutcomeFilter.All;
    private IReadOnlyList<FileOperationRecord> _filteredResultRecords = [];
    private string? _csvExportStatusMessage;

    private UndoEligibility _undoEligibility = new() { CanUndo = false, Reason = "No previous organization run is recorded yet." };
    private UndoResult? _latestUndoResult;
    private bool _isUndoing;
    private IReadOnlyList<ActivityLogEvent> _activityEvents = [];

    private AppTheme _settingsTheme = AppTheme.Light;
    private OperationMode _settingsDefaultMode = OperationMode.Move;
    private CollisionPolicy _settingsDefaultCollision = CollisionPolicy.Rename;
    private bool _settingsIncludeSubfoldersDefault;
    private bool _settingsDetectDuplicatesDefault;
    private bool _settingsOrganizeUnmatchedToOther = true;
    private bool _settingsSkipHiddenAndSystem = true;
    private string? _settingsErrorMessage;
    private string? _settingsSuccessMessage;

    public MainViewModel(
        SettingsService? settingsService = null,
        OperationJournalService? journalService = null,
        LocalDiagnosticLogger? logger = null,
        IDialogService? dialogService = null)
    {
        _uiContext = SynchronizationContext.Current;
        var appDataDir = settingsService?.AppDataDirectory ?? PathSafetyGuard.GetDefaultAppDataDirectory();
        _settingsService = settingsService ?? new SettingsService(appDataDir);
        _journalService = journalService ?? new OperationJournalService(appDataDir);
        _logger = logger ?? new LocalDiagnosticLogger(appDataDir);
        _dialogService = dialogService ?? new WpfDialogService();
        _profileService = new ProfileService();
        _recycleBinService = new WindowsRecycleBinService();
        _fileUtilitiesService = new FileUtilitiesService(_recycleBinService, _journalService);
        _bulkRenameService = new BulkRenameService(_journalService);

        _planner = new OrganizationPlanner();
        _executor = new OrganizationExecutor(_journalService, _logger);
        _undoService = new UndoService(_journalService, _logger);
        _batchService = new BatchOrganizationService(_executor, _planner);
        _watchService = new FolderWatchService();
        _scheduleService = new InAppScheduleService(
            _watchService, _planner, _executor, _journalService,
            _settings.ScheduleConfig,
            _settings.CategoryRules,
            _settings.AdvancedRules,
            appDataDir);
        _scheduleService.RunCompleted += OnAutomationRunCompleted;

        NavigateCommand = new RelayCommand(param =>
        {
            if (param is NavigationSection section)
            {
                CurrentSection = section;
            }
            else if (param is string text && Enum.TryParse<NavigationSection>(text, ignoreCase: true, out var parsed))
            {
                CurrentSection = parsed;
            }
        }, _ => !IsExecuting && !IsUndoing);

        ChooseFolderCommand = new AsyncRelayCommand(ChooseFolderAndPreviewAsync, () => !IsScanning && !IsExecuting);
        SelectRecentFolderCommand = new AsyncRelayCommand(
            param => SelectFolderAndPreviewAsync(param as string),
            _ => !IsScanning && !IsExecuting);

        RunPreviewCommand = new AsyncRelayCommand(RunPreviewAsync, () => HasSelectedFolder && !IsScanning && !IsExecuting);
        CancelScanCommand = new RelayCommand(() => _scanCts?.Cancel(), () => IsScanning);

        ResetFiltersCommand = new RelayCommand(ResetFilters);
        ToggleSortDirectionCommand = new RelayCommand(() => SortDescending = !SortDescending);
        SortByFieldCommand = new RelayCommand(param =>
        {
            if (param is string fieldName && Enum.TryParse<PreviewSortField>(fieldName, ignoreCase: true, out var field))
            {
                if (SelectedSortField == field)
                {
                    SortDescending = !SortDescending;
                }
                else
                {
                    SelectedSortField = field;
                    SortDescending = false;
                }
            }
        });

        ProceedToReviewCommand = new RelayCommand(
            ProceedToReview,
            () => HasPlan && !IsPreviewOutdated && ActionableCount > 0 && !IsScanning && !IsExecuting);

        BackToPreviewCommand = new RelayCommand(
            () => CurrentSection = NavigationSection.Preview,
            () => !IsExecuting);

        StartOrganizationCommand = new AsyncRelayCommand(
            ExecutePlanAsync,
            CanStartOrganization);

        CancelExecutionCommand = new RelayCommand(
            () => _executionCts?.Cancel(),
            () => IsExecuting);

        ExportCsvReportCommand = new AsyncRelayCommand(
            ExportCsvReportAsync,
            () => LatestJournalEntry is not null && LatestJournalEntry.Records.Count > 0);

        OpenOrganizedFolderCommand = new RelayCommand(
            () =>
            {
                var path = LatestJournalEntry?.SourceFolderPath ?? SelectedFolderPath;
                if (!string.IsNullOrWhiteSpace(path))
                {
                    _dialogService.OpenFolderInExplorer(path);
                }
            },
            () => !string.IsNullOrWhiteSpace(LatestJournalEntry?.SourceFolderPath ?? SelectedFolderPath));

        OpenLogsFolderCommand = new RelayCommand(
            () =>
            {
                Directory.CreateDirectory(_logger.LogsDirectory);
                _dialogService.OpenFolderInExplorer(_logger.LogsDirectory);
            });

        UndoLastOperationCommand = new AsyncRelayCommand(
            UndoLastOperationAsync,
            () => UndoEligibility.CanUndo && !IsExecuting && !IsUndoing);

        AddCategoryRuleCommand = new RelayCommand(AddCustomCategoryRule);
        RemoveCategoryRuleCommand = new RelayCommand(param =>
        {
            if (param is EditableRuleViewModel rule && rule.CanRemoveRule)
            {
                EditableRules.Remove(rule);
                SettingsSuccessMessage = null;
            }
        });
        ResetDefaultRulesCommand = new RelayCommand(ResetRulesToDefaults);
        SaveSettingsCommand = new AsyncRelayCommand(SaveSettingsAsync);

        // V2: Profile commands
        CreateProfileCommand = new AsyncRelayCommand(CreateProfileAsync);
        ExportProfileCommand = new AsyncRelayCommand(param => ExportProfileAsync(param as string));
        ImportProfileCommand = new AsyncRelayCommand(ImportProfileAsync);
        DeleteProfileCommand = new AsyncRelayCommand(param => DeleteProfileAsync(param as string));
        TogglePinProfileCommand = new AsyncRelayCommand(param => TogglePinProfileAsync(param as string));
        ApplyProfileCommand = new AsyncRelayCommand(param => ApplyProfileAsync(param as string));

        // V2: Batch commands
        GenerateBatchPreviewCommand = new AsyncRelayCommand(GenerateBatchPreviewAsync);
        ExecuteBatchCommand = new AsyncRelayCommand(ExecuteBatchAsync);

        // V2: Watch commands
        StartWatchingCommand = new AsyncRelayCommand(param => StartWatchingAsync(param as string));
        StopWatchingCommand = new AsyncRelayCommand(param => StopWatchingAsync(param as string));
        PauseWatchingCommand = new RelayCommand(PauseWatching);
        ResumeWatchingCommand = new RelayCommand(ResumeWatching);
        ClearWatchQueueCommand = new RelayCommand(ClearWatchQueue);
        RefreshWatchStatusCommand = new RelayCommand(NotifyWatchStateChanged);

        // V2: Scheduler commands
        ToggleSchedulerCommand = new RelayCommand(ToggleScheduler);
        ApplySchedulerSettingsCommand = new AsyncRelayCommand(ApplySchedulerSettingsAsync);
        RunSchedulerNowCommand = new AsyncRelayCommand(RunSchedulerNowAsync);

        // V2: File Utilities commands
        ScanLargeFilesCommand = new AsyncRelayCommand(ScanLargeFilesAsync);
        ScanDuplicatesCommand = new AsyncRelayCommand(ScanDuplicatesAsync);
        CleanEmptyFoldersCommand = new AsyncRelayCommand(CleanEmptyFoldersAsync);
        ComputeIntegrityCommand = new AsyncRelayCommand(ComputeIntegrityAsync);
        PreviewBulkRenameCommand = new RelayCommand(PreviewBulkRename, () => HasSelectedFolder && !IsUtilityBusy);
        ExecuteBulkRenameCommand = new AsyncRelayCommand(ExecuteBulkRenameAsync, () => BulkRenamePlan?.CanExecute == true && !IsUtilityBusy);
        UndoBulkRenameCommand = new AsyncRelayCommand(UndoBulkRenameAsync, () => !IsUtilityBusy);
        OpenUtilityItemFolderCommand = new RelayCommand(OpenUtilityItemFolder);
        OpenQuickFolderCommand = new AsyncRelayCommand(
            param => SelectFolderAndPreviewAsync(param as string),
            _ => !IsScanning && !IsExecuting);
        ToggleThemeCommand = new AsyncRelayCommand(ToggleThemeAsync);
        AddAutomationFolderCommand = new AsyncRelayCommand(AddAutomationFolderAsync);
        AddCurrentFolderToAutomationCommand = new AsyncRelayCommand(
            () => AddAutomationFolderPathAsync(SelectedFolderPath));
        AddQuickFolderToAutomationCommand = new AsyncRelayCommand(
            param => AddAutomationFolderPathAsync(param as string));
        RemoveAutomationFolderCommand = new AsyncRelayCommand(
            param => RemoveAutomationFolderAsync(param as string));
        SaveDesktopIntegrationCommand = new AsyncRelayCommand(SaveDesktopIntegrationAsync);
    }

    public ObservableCollection<string> RecentFolders { get; } = [];

    public string DownloadsFolderPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

    public string DesktopFolderPath =>
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

    public string DocumentsFolderPath =>
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    public string PicturesFolderPath =>
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);

    public string ThemeToggleLabel => SettingsTheme == AppTheme.Dark ? "Light mode" : "Dark mode";

    public int ProfileCount => Profiles.Count;

    public int PinnedProfileCount => PinnedProfiles.Count;

    public int RecentFolderCount => RecentFolders.Count;

    public int CategoryRuleCount => EditableRules.Count(r => r.IsEnabled);

    public int ActiveWatchCount => WatchStatus.ActiveWatchCount;

    public int WatchQueueCount => WatchStatus.QueuedFilesCount;

    public string SchedulerSummary => ScheduleStatus.StatusMessage;

    public int AutomationFolderCount => AutomationFolders.Count;

    public string AutomationToggleLabel => IsSchedulerEnabled ? "Pause automation" : "Turn automation on";

    public string AutomationModeLabel => SchedulerActionMode == ScheduleActionMode.RunSafeNonOverwritingProfile
        ? "Auto-organize safely"
        : "Review only";

    public ObservableCollection<string> AvailableCategories { get; } = ["All"];

    public ObservableCollection<string> AvailableExtensions { get; } = ["All"];

    public ObservableCollection<EditableRuleViewModel> EditableRules { get; } = [];

    public RelayCommand NavigateCommand { get; }

    public AsyncRelayCommand ChooseFolderCommand { get; }

    public AsyncRelayCommand SelectRecentFolderCommand { get; }

    public AsyncRelayCommand RunPreviewCommand { get; }

    public RelayCommand CancelScanCommand { get; }

    public RelayCommand ResetFiltersCommand { get; }

    public RelayCommand ToggleSortDirectionCommand { get; }

    public RelayCommand SortByFieldCommand { get; }

    public RelayCommand ProceedToReviewCommand { get; }

    public RelayCommand BackToPreviewCommand { get; }

    public AsyncRelayCommand StartOrganizationCommand { get; }

    public RelayCommand CancelExecutionCommand { get; }

    public AsyncRelayCommand ExportCsvReportCommand { get; }

    public RelayCommand OpenOrganizedFolderCommand { get; }

    public RelayCommand OpenLogsFolderCommand { get; }

    public AsyncRelayCommand UndoLastOperationCommand { get; }

    public RelayCommand AddCategoryRuleCommand { get; }

    public RelayCommand RemoveCategoryRuleCommand { get; }

    public RelayCommand ResetDefaultRulesCommand { get; }

    public AsyncRelayCommand SaveSettingsCommand { get; }

    // V2: Profile commands
    public AsyncRelayCommand CreateProfileCommand { get; }
    public AsyncRelayCommand ExportProfileCommand { get; }
    public AsyncRelayCommand ImportProfileCommand { get; }
    public AsyncRelayCommand DeleteProfileCommand { get; }
    public AsyncRelayCommand TogglePinProfileCommand { get; }
    public AsyncRelayCommand ApplyProfileCommand { get; }

    // V2: Batch commands
    public AsyncRelayCommand GenerateBatchPreviewCommand { get; }
    public AsyncRelayCommand ExecuteBatchCommand { get; }

    // V2: Watch commands
    public AsyncRelayCommand StartWatchingCommand { get; }
    public AsyncRelayCommand StopWatchingCommand { get; }
    public RelayCommand PauseWatchingCommand { get; }
    public RelayCommand ResumeWatchingCommand { get; }
    public RelayCommand ClearWatchQueueCommand { get; }
    public RelayCommand RefreshWatchStatusCommand { get; }

    // V2: Scheduler commands
    public RelayCommand ToggleSchedulerCommand { get; }
    public AsyncRelayCommand ApplySchedulerSettingsCommand { get; }
    public AsyncRelayCommand RunSchedulerNowCommand { get; }

    // V2: File Utilities commands
    public AsyncRelayCommand ScanLargeFilesCommand { get; }
    public AsyncRelayCommand ScanDuplicatesCommand { get; }
    public AsyncRelayCommand CleanEmptyFoldersCommand { get; }
    public AsyncRelayCommand ComputeIntegrityCommand { get; }
    public RelayCommand PreviewBulkRenameCommand { get; }
    public AsyncRelayCommand ExecuteBulkRenameCommand { get; }
    public AsyncRelayCommand UndoBulkRenameCommand { get; }
    public RelayCommand OpenUtilityItemFolderCommand { get; }
    public AsyncRelayCommand OpenQuickFolderCommand { get; }
    public AsyncRelayCommand ToggleThemeCommand { get; }
    public AsyncRelayCommand AddAutomationFolderCommand { get; }
    public AsyncRelayCommand AddCurrentFolderToAutomationCommand { get; }
    public AsyncRelayCommand AddQuickFolderToAutomationCommand { get; }
    public AsyncRelayCommand RemoveAutomationFolderCommand { get; }
    public AsyncRelayCommand SaveDesktopIntegrationCommand { get; }

    public string AppVersion { get; } =
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";

    public string CreatorCredit => "Created by Shohan Khan";

    public string MitLicenseText { get; } = """
        MIT License

        Copyright (c) 2026 Shohan Khan

        Permission is hereby granted, free of charge, to any person obtaining a copy
        of this software and associated documentation files (the "Software"), to deal
        in the Software without restriction, including without limitation the rights
        to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
        copies of the Software, and to permit persons to whom the Software is
        furnished to do so, subject to the following conditions:

        The above copyright notice and this permission notice shall be included in all
        copies or substantial portions of the Software.

        THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
        IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
        FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
        AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
        LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
        OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
        SOFTWARE.
        """;

    public NavigationSection CurrentSection
    {
        get => _currentSection;
        set
        {
            if (SetProperty(ref _currentSection, value))
            {
                OnPropertyChanged(nameof(ActiveWorkflowStep));
                OnPropertyChanged(nameof(IsWorkflowHeaderVisible));
                OnPropertyChanged(nameof(ModeSafetyBadgeText));
                OnPropertyChanged(nameof(IsFileChangingScreen));
            }
        }
    }

    public int ActiveWorkflowStep => CurrentSection switch
    {
        NavigationSection.Home => 1,
        NavigationSection.Preview => 2,
        NavigationSection.ReviewAndOrganize => IsExecuting ? 4 : 3,
        NavigationSection.ResultsAndUndo => 5,
        _ => 0
    };

    public bool IsWorkflowHeaderVisible =>
        CurrentSection is NavigationSection.Home
            or NavigationSection.Preview
            or NavigationSection.ReviewAndOrganize
            or NavigationSection.ResultsAndUndo;

    public bool IsFileChangingScreen => CurrentSection == NavigationSection.ReviewAndOrganize;

    public string ModeSafetyBadgeText =>
        CurrentSection == NavigationSection.ReviewAndOrganize
            ? "ACTION STAGE — CHANGES FILES WHEN STARTED"
            : "PREVIEW MODE — NO FILES ARE MODIFIED";

    public string SelectedFolderPath
    {
        get => _selectedFolderPath;
        private set
        {
            if (SetProperty(ref _selectedFolderPath, value))
            {
                OnPropertyChanged(nameof(HasSelectedFolder));
                OnPropertyChanged(nameof(SelectedFolderDisplayName));
                OnPropertyChanged(nameof(UtilityFolderDisplay));
                PreviewBulkRenameCommand.NotifyCanExecuteChanged();
                RunPreviewCommand.NotifyCanExecuteChanged();
                OpenOrganizedFolderCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool HasSelectedFolder => !string.IsNullOrWhiteSpace(SelectedFolderPath);

    public string SelectedFolderDisplayName =>
        HasSelectedFolder ? Path.GetFileName(SelectedFolderPath) : "No folder selected";

    public string? FolderStatusError
    {
        get => _folderStatusError;
        private set => SetProperty(ref _folderStatusError, value);
    }

    public string? FolderStatusGuidance
    {
        get => _folderStatusGuidance;
        private set => SetProperty(ref _folderStatusGuidance, value);
    }

    public OperationMode SelectedOperationMode
    {
        get => _selectedOperationMode;
        set
        {
            if (SetProperty(ref _selectedOperationMode, value))
            {
                MarkPreviewOutdatedIfNeeded();
                OnPropertyChanged(nameof(SelectedOperationModeSummary));
                OnPropertyChanged(nameof(StartActionButtonLabel));
            }
        }
    }

    public string SelectedOperationModeSummary =>
        SelectedOperationMode == OperationMode.Move
            ? "Move files into category folders (can be undone safely when not replacing existing files)"
            : "Copy files into category folders (keeps original files untouched)";

    public CollisionPolicy SelectedCollisionPolicy
    {
        get => _selectedCollisionPolicy;
        set
        {
            if (SetProperty(ref _selectedCollisionPolicy, value))
            {
                ExplicitReplaceConfirmed = false;
                MarkPreviewOutdatedIfNeeded();
                OnPropertyChanged(nameof(SelectedCollisionPolicySummary));
                OnPropertyChanged(nameof(RequiresReplaceConfirmation));
                StartOrganizationCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public string SelectedCollisionPolicySummary => SelectedCollisionPolicy switch
    {
        CollisionPolicy.Rename => "Rename incoming file automatically (never overwrites)",
        CollisionPolicy.Skip => "Skip any file whose name already exists at destination",
        CollisionPolicy.Replace => "Replace existing destination file (destructive — cannot be undone)",
        _ => string.Empty
    };

    public bool IncludeSubfolders
    {
        get => _includeSubfolders;
        set
        {
            if (SetProperty(ref _includeSubfolders, value))
            {
                MarkPreviewOutdatedIfNeeded();
            }
        }
    }

    public bool DetectDuplicates
    {
        get => _detectDuplicates;
        set
        {
            if (SetProperty(ref _detectDuplicates, value))
            {
                MarkPreviewOutdatedIfNeeded();
            }
        }
    }

    public bool IsPreviewOutdated
    {
        get => _isPreviewOutdated;
        private set
        {
            if (SetProperty(ref _isPreviewOutdated, value))
            {
                ProceedToReviewCommand.NotifyCanExecuteChanged();
                StartOrganizationCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool IsScanning
    {
        get => _isScanning;
        private set
        {
            if (SetProperty(ref _isScanning, value))
            {
                ChooseFolderCommand.NotifyCanExecuteChanged();
                SelectRecentFolderCommand.NotifyCanExecuteChanged();
                RunPreviewCommand.NotifyCanExecuteChanged();
                CancelScanCommand.NotifyCanExecuteChanged();
                ProceedToReviewCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public string ScanStatusMessage
    {
        get => _scanStatusMessage;
        private set => SetProperty(ref _scanStatusMessage, value);
    }

    public int ScanDiscoveredCount
    {
        get => _scanDiscoveredCount;
        private set => SetProperty(ref _scanDiscoveredCount, value);
    }

    public OrganizationPlan? CurrentPlan
    {
        get => _currentPlan;
        private set
        {
            if (SetProperty(ref _currentPlan, value))
            {
                OnPropertyChanged(nameof(HasPlan));
                OnPropertyChanged(nameof(TotalScannedCount));
                OnPropertyChanged(nameof(ActionableCount));
                OnPropertyChanged(nameof(SkippedCount));
                OnPropertyChanged(nameof(CollisionCount));
                OnPropertyChanged(nameof(ReplaceCount));
                OnPropertyChanged(nameof(DuplicateFileCount));
                OnPropertyChanged(nameof(DuplicateGroupCount));
                OnPropertyChanged(nameof(FormattedActionableBytes));
                OnPropertyChanged(nameof(HasScanIssues));
                OnPropertyChanged(nameof(ScanIssues));
                OnPropertyChanged(nameof(CategoryBreakdown));
                OnPropertyChanged(nameof(DestinationFoldersSummary));
                OnPropertyChanged(nameof(RequiresReplaceConfirmation));
                OnPropertyChanged(nameof(StartActionButtonLabel));
                ProceedToReviewCommand.NotifyCanExecuteChanged();
                StartOrganizationCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool HasPlan => CurrentPlan is not null;

    public int TotalScannedCount => CurrentPlan?.TotalScannedCount ?? 0;

    public int ActionableCount => CurrentPlan?.ActionableCount ?? 0;

    public int SkippedCount => CurrentPlan?.SkippedCount ?? 0;

    public int CollisionCount => CurrentPlan?.CollisionCount ?? 0;

    public int ReplaceCount => CurrentPlan?.ReplaceCount ?? 0;

    public int DuplicateFileCount => CurrentPlan?.DuplicateFileCount ?? 0;

    public int DuplicateGroupCount => CurrentPlan?.DuplicateGroupCount ?? 0;

    public string FormattedActionableBytes => CurrentPlan?.FormattedActionableBytes ?? "0 B";

    public bool HasScanIssues => CurrentPlan?.HasIssues == true;

    public IReadOnlyList<ScanIssue> ScanIssues => CurrentPlan?.ScanIssues ?? [];

    public IReadOnlyList<CategorySummaryItem> CategoryBreakdown => CurrentPlan?.CategoryBreakdown ?? [];

    public string DestinationFoldersSummary =>
        CurrentPlan is null || CurrentPlan.CategoryBreakdown.Count == 0
            ? "No destination folders needed"
            : string.Join(", ", CurrentPlan.CategoryBreakdown.Select(c => $"{c.DestinationFolderName} ({c.FileCount})"));

    public IReadOnlyList<FilePreviewItem> FilteredPreviewItems
    {
        get => _filteredPreviewItems;
        private set
        {
            if (SetProperty(ref _filteredPreviewItems, value))
            {
                OnPropertyChanged(nameof(FilteredCount));
                OnPropertyChanged(nameof(IsPreviewEmptyAfterFilter));
            }
        }
    }

    public int FilteredCount => FilteredPreviewItems.Count;

    public bool IsPreviewEmptyAfterFilter =>
        HasPlan && TotalScannedCount > 0 && FilteredPreviewItems.Count == 0;

    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetProperty(ref _searchQuery, value))
            {
                ApplyPreviewFilters();
            }
        }
    }

    public string SelectedCategoryFilter
    {
        get => _selectedCategoryFilter;
        set
        {
            if (SetProperty(ref _selectedCategoryFilter, value ?? "All"))
            {
                ApplyPreviewFilters();
            }
        }
    }

    public string SelectedExtensionFilter
    {
        get => _selectedExtensionFilter;
        set
        {
            if (SetProperty(ref _selectedExtensionFilter, value ?? "All"))
            {
                ApplyPreviewFilters();
            }
        }
    }

    public SizeFilterPreset SelectedSizePreset
    {
        get => _selectedSizePreset;
        set
        {
            if (SetProperty(ref _selectedSizePreset, value))
            {
                ApplyPreviewFilters();
            }
        }
    }

    public DateFilterPreset SelectedDatePreset
    {
        get => _selectedDatePreset;
        set
        {
            if (SetProperty(ref _selectedDatePreset, value))
            {
                ApplyPreviewFilters();
            }
        }
    }

    public PreviewQuickScope SelectedQuickScope
    {
        get => _selectedQuickScope;
        set
        {
            if (SetProperty(ref _selectedQuickScope, value))
            {
                ApplyPreviewFilters();
            }
        }
    }

    public PreviewSortField SelectedSortField
    {
        get => _selectedSortField;
        set
        {
            if (SetProperty(ref _selectedSortField, value))
            {
                ApplyPreviewFilters();
            }
        }
    }

    public bool SortDescending
    {
        get => _sortDescending;
        set
        {
            if (SetProperty(ref _sortDescending, value))
            {
                OnPropertyChanged(nameof(SortDirectionLabel));
                ApplyPreviewFilters();
            }
        }
    }

    public string SortDirectionLabel => SortDescending ? "Descending" : "Ascending";

    public bool RequiresReplaceConfirmation =>
        (CurrentPlan?.Options.CollisionPolicy ?? SelectedCollisionPolicy) == CollisionPolicy.Replace;

    public bool ExplicitReplaceConfirmed
    {
        get => _explicitReplaceConfirmed;
        set
        {
            if (SetProperty(ref _explicitReplaceConfirmed, value))
            {
                StartOrganizationCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public string StartActionButtonLabel =>
        (CurrentPlan?.Options.OperationMode ?? SelectedOperationMode) == OperationMode.Move
            ? $"Move {ActionableCount} File(s) Now"
            : $"Copy {ActionableCount} File(s) Now";

    public bool IsExecuting
    {
        get => _isExecuting;
        private set
        {
            if (SetProperty(ref _isExecuting, value))
            {
                OnPropertyChanged(nameof(ActiveWorkflowStep));
                NavigateCommand.NotifyCanExecuteChanged();
                ChooseFolderCommand.NotifyCanExecuteChanged();
                RunPreviewCommand.NotifyCanExecuteChanged();
                BackToPreviewCommand.NotifyCanExecuteChanged();
                StartOrganizationCommand.NotifyCanExecuteChanged();
                CancelExecutionCommand.NotifyCanExecuteChanged();
                UndoLastOperationCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public double ExecutionPercent
    {
        get => _executionPercent;
        private set => SetProperty(ref _executionPercent, value);
    }

    public int ExecutionProcessed
    {
        get => _executionProcessed;
        private set => SetProperty(ref _executionProcessed, value);
    }

    public int ExecutionTotal
    {
        get => _executionTotal;
        private set => SetProperty(ref _executionTotal, value);
    }

    public int ExecutionSucceeded
    {
        get => _executionSucceeded;
        private set => SetProperty(ref _executionSucceeded, value);
    }

    public int ExecutionSkipped
    {
        get => _executionSkipped;
        private set => SetProperty(ref _executionSkipped, value);
    }

    public int ExecutionFailed
    {
        get => _executionFailed;
        private set => SetProperty(ref _executionFailed, value);
    }

    public string ExecutionCurrentActivity
    {
        get => _executionCurrentActivity;
        private set => SetProperty(ref _executionCurrentActivity, value);
    }

    public OperationJournalEntry? LatestJournalEntry
    {
        get => _latestJournalEntry;
        private set
        {
            if (SetProperty(ref _latestJournalEntry, value))
            {
                ApplyResultFilter();
                OnPropertyChanged(nameof(HasLatestJournalEntry));
                OnPropertyChanged(nameof(LatestRunHeadline));
                OnPropertyChanged(nameof(LatestRunSummary));
                OnPropertyChanged(nameof(LatestRunIsAllSuccess));
                OnPropertyChanged(nameof(LatestRunHasWarningsOrFailures));
                ExportCsvReportCommand.NotifyCanExecuteChanged();
                OpenOrganizedFolderCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool HasLatestJournalEntry => LatestJournalEntry is not null;

    public IReadOnlyList<ActivityLogEvent> ActivityEvents
    {
        get => _activityEvents;
        private set
        {
            if (SetProperty(ref _activityEvents, value))
            {
                OnPropertyChanged(nameof(ActivityEventCount));
                OnPropertyChanged(nameof(RecentActivityEvents));
            }
        }
    }

    public int ActivityEventCount => ActivityEvents.Count;

    public IReadOnlyList<ActivityLogEvent> RecentActivityEvents => ActivityEvents.Take(5).ToList();

    public string LatestRunHeadline => LatestJournalEntry?.CompletionState switch
    {
        RunCompletionState.Completed => "Organization completed",
        RunCompletionState.CompletedWithSkips => "Organization completed with skipped files",
        RunCompletionState.PartiallyCompleted => "Partially completed — some files need attention",
        RunCompletionState.Cancelled => "Operation stopped safely by user",
        RunCompletionState.Failed => "Could not complete file organization",
        _ => "No recent operation recorded"
    };

    public string LatestRunSummary =>
        LatestJournalEntry?.SummaryMessage ?? "Run a folder preview and start organizing to view detailed results here.";

    public bool LatestRunIsAllSuccess =>
        LatestJournalEntry?.CompletionState is RunCompletionState.Completed or RunCompletionState.CompletedWithSkips;

    public bool LatestRunHasWarningsOrFailures =>
        LatestJournalEntry?.CompletionState is RunCompletionState.PartiallyCompleted
            or RunCompletionState.Failed
            or RunCompletionState.Cancelled;

    public ResultOutcomeFilter SelectedResultFilter
    {
        get => _selectedResultFilter;
        set
        {
            if (SetProperty(ref _selectedResultFilter, value))
            {
                ApplyResultFilter();
            }
        }
    }

    public IReadOnlyList<FileOperationRecord> FilteredResultRecords
    {
        get => _filteredResultRecords;
        private set => SetProperty(ref _filteredResultRecords, value);
    }

    public string? CsvExportStatusMessage
    {
        get => _csvExportStatusMessage;
        private set => SetProperty(ref _csvExportStatusMessage, value);
    }

    public UndoEligibility UndoEligibility
    {
        get => _undoEligibility;
        private set
        {
            if (SetProperty(ref _undoEligibility, value))
            {
                UndoLastOperationCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public UndoResult? LatestUndoResult
    {
        get => _latestUndoResult;
        private set
        {
            if (SetProperty(ref _latestUndoResult, value))
            {
                OnPropertyChanged(nameof(HasUndoResult));
            }
        }
    }

    public bool HasUndoResult => LatestUndoResult is not null;

    public bool IsUndoing
    {
        get => _isUndoing;
        private set
        {
            if (SetProperty(ref _isUndoing, value))
            {
                NavigateCommand.NotifyCanExecuteChanged();
                UndoLastOperationCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public AppTheme SettingsTheme
    {
        get => _settingsTheme;
        set
        {
            if (SetProperty(ref _settingsTheme, value))
            {
                ThemeManager.ApplyTheme(value);
                OnPropertyChanged(nameof(ThemeToggleLabel));
            }
        }
    }

    public OperationMode SettingsDefaultMode
    {
        get => _settingsDefaultMode;
        set => SetProperty(ref _settingsDefaultMode, value);
    }

    public CollisionPolicy SettingsDefaultCollision
    {
        get => _settingsDefaultCollision;
        set => SetProperty(ref _settingsDefaultCollision, value);
    }

    public bool SettingsIncludeSubfoldersDefault
    {
        get => _settingsIncludeSubfoldersDefault;
        set => SetProperty(ref _settingsIncludeSubfoldersDefault, value);
    }

    public bool SettingsDetectDuplicatesDefault
    {
        get => _settingsDetectDuplicatesDefault;
        set => SetProperty(ref _settingsDetectDuplicatesDefault, value);
    }

    public bool SettingsOrganizeUnmatchedToOther
    {
        get => _settingsOrganizeUnmatchedToOther;
        set => SetProperty(ref _settingsOrganizeUnmatchedToOther, value);
    }

    public bool SettingsSkipHiddenAndSystem
    {
        get => _settingsSkipHiddenAndSystem;
        set => SetProperty(ref _settingsSkipHiddenAndSystem, value);
    }

    public string? SettingsErrorMessage
    {
        get => _settingsErrorMessage;
        private set => SetProperty(ref _settingsErrorMessage, value);
    }

    public string? SettingsSuccessMessage
    {
        get => _settingsSuccessMessage;
        private set => SetProperty(ref _settingsSuccessMessage, value);
    }

    // V2: Profile properties
    public IReadOnlyList<OrganizationProfile> Profiles =>
        _settings.Profiles?.OrderByDescending(p => p.IsPinned).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList()
        ?? [];

    public IReadOnlyList<OrganizationProfile> PinnedProfiles =>
        Profiles.Where(p => p.IsPinned).ToList();

    public bool IsProfilesViewVisible
    {
        get => _isProfilesViewVisible;
        set => SetProperty(ref _isProfilesViewVisible, value);
    }

    public string NewProfileName
    {
        get => _newProfileName;
        set => SetProperty(ref _newProfileName, value);
    }

    public string NewProfileDescription
    {
        get => _newProfileDescription;
        set => SetProperty(ref _newProfileDescription, value);
    }

    public string? ProfileErrorMessage
    {
        get => _profileErrorMessage;
        private set => SetProperty(ref _profileErrorMessage, value);
    }

    public string? ProfileSuccessMessage
    {
        get => _profileSuccessMessage;
        private set => SetProperty(ref _profileSuccessMessage, value);
    }

    // V2: Batch properties
    public bool IsBatchPreviewVisible
    {
        get => _isBatchPreviewVisible;
        set => SetProperty(ref _isBatchPreviewVisible, value);
    }

    public BatchPreviewPlan? BatchPreviewPlan
    {
        get => _batchPreviewPlan;
        private set
        {
            if (SetProperty(ref _batchPreviewPlan, value))
            {
                OnPropertyChanged(nameof(CanStartBatch));
                OnPropertyChanged(nameof(BatchSummaryText));
                OnPropertyChanged(nameof(BatchJobs));
            }
        }
    }

    public bool CanStartBatch => BatchPreviewPlan?.CanStartBatch == true;

    public string BatchSummaryText => BatchPreviewPlan switch
    {
        null => "No batch preview generated yet.",
        { HasAnySafetyError: true } => $"Blocked: {BatchPreviewPlan.SafetyErrorJobsCount} folder(s) have safety errors.",
        { TotalActionableFiles: 0 } => "No files ready to organize in selected folders.",
        _ => $"{BatchPreviewPlan.TotalActionableFiles} file(s) ready across {BatchPreviewPlan.TotalJobsCount} folder(s)."
    };

    public string? BatchStatusMessage
    {
        get => _batchStatusMessage;
        private set => SetProperty(ref _batchStatusMessage, value);
    }

    // V2: Watch & Schedule properties
    public bool IsWatchViewVisible
    {
        get => _isWatchViewVisible;
        set => SetProperty(ref _isWatchViewVisible, value);
    }

    public WatchServiceStatus WatchStatus => _watchService.GetStatus();

    public IReadOnlyList<WatchedFileQueueItem> WatchQueue => _watchService.Queue;

    public string? WatchStatusMessage
    {
        get => _watchStatusMessage;
        private set => SetProperty(ref _watchStatusMessage, value);
    }

    public ScheduleStatus ScheduleStatus => _scheduleService.GetStatus();

    public bool IsSchedulerEnabled
    {
        get => _isSchedulerEnabled;
        set
        {
            if (SetProperty(ref _isSchedulerEnabled, value))
            {
                _settings.ScheduleConfig.IsEnabled = value;
                OnPropertyChanged(nameof(AutomationToggleLabel));
            }
        }
    }

    public int SchedulerIntervalMinutes
    {
        get => _schedulerIntervalMinutes;
        set
        {
            if (SetProperty(ref _schedulerIntervalMinutes, Math.Clamp(value, 1, 10080)))
            {
                _settings.ScheduleConfig.IntervalMinutes = value;
            }
        }
    }

    public bool SchedulerUseQuietHours
    {
        get => _schedulerUseQuietHours;
        set
        {
            if (SetProperty(ref _schedulerUseQuietHours, value))
            {
                _settings.ScheduleConfig.UseQuietHours = value;
            }
        }
    }

    public int SchedulerQuietStartHour
    {
        get => _schedulerQuietStartHour;
        set
        {
            if (SetProperty(ref _schedulerQuietStartHour, Math.Clamp(value, 0, 23)))
            {
                _settings.ScheduleConfig.QuietHoursStartHour = value;
            }
        }
    }

    public int SchedulerQuietEndHour
    {
        get => _schedulerQuietEndHour;
        set
        {
            if (SetProperty(ref _schedulerQuietEndHour, Math.Clamp(value, 0, 23)))
            {
                _settings.ScheduleConfig.QuietHoursEndHour = value;
            }
        }
    }

    public string? SchedulerStatusMessage
    {
        get => _schedulerStatusMessage;
        private set => SetProperty(ref _schedulerStatusMessage, value);
    }

    public ScheduleActionMode SchedulerActionMode
    {
        get => _schedulerActionMode;
        set
        {
            if (SetProperty(ref _schedulerActionMode, value))
            {
                OnPropertyChanged(nameof(AutomationModeLabel));
                OnPropertyChanged(nameof(IsAutoOrganizeMode));
            }
        }
    }

    public bool IsAutoOrganizeMode =>
        SchedulerActionMode == ScheduleActionMode.RunSafeNonOverwritingProfile;

    public CollisionPolicy SchedulerCollisionPolicy
    {
        get => _schedulerCollisionPolicy;
        set => SetProperty(ref _schedulerCollisionPolicy,
            value == CollisionPolicy.Replace ? CollisionPolicy.Rename : value);
    }

    public bool SchedulerIncludeSubfolders
    {
        get => _schedulerIncludeSubfolders;
        set => SetProperty(ref _schedulerIncludeSubfolders, value);
    }

    public int SchedulerMinimumFileAgeMinutes
    {
        get => _schedulerMinimumFileAgeMinutes;
        set => SetProperty(ref _schedulerMinimumFileAgeMinutes, Math.Clamp(value, 0, 10080));
    }

    public bool SchedulerRunOnStartup
    {
        get => _schedulerRunOnStartup;
        set => SetProperty(ref _schedulerRunOnStartup, value);
    }

    public bool SchedulerNotifyOnCompletion
    {
        get => _schedulerNotifyOnCompletion;
        set => SetProperty(ref _schedulerNotifyOnCompletion, value);
    }

    public bool IsAutomationRunning
    {
        get => _isAutomationRunning;
        private set
        {
            if (SetProperty(ref _isAutomationRunning, value))
            {
                StartOrganizationCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public IReadOnlyList<string> AutomationFolders =>
        _settings.ScheduleConfig.EffectiveFolderPaths;

    public bool StartWithWindows
    {
        get => _startWithWindows;
        set => SetProperty(ref _startWithWindows, value);
    }

    public bool StartMinimizedToTray
    {
        get => _startMinimizedToTray;
        set => SetProperty(ref _startMinimizedToTray, value);
    }

    public bool MinimizeToTrayOnClose
    {
        get => _minimizeToTrayOnClose;
        set => SetProperty(ref _minimizeToTrayOnClose, value);
    }

    public bool ShowTrayNotifications
    {
        get => _showTrayNotifications;
        set => SetProperty(ref _showTrayNotifications, value);
    }

    public string? DesktopIntegrationStatusMessage
    {
        get => _desktopIntegrationStatusMessage;
        private set => SetProperty(ref _desktopIntegrationStatusMessage, value);
    }

    public event EventHandler<string>? TrayNotificationRequested;

    // V2: File Utilities properties
    public bool IsUtilitiesViewVisible
    {
        get => _isUtilitiesViewVisible;
        set => SetProperty(ref _isUtilitiesViewVisible, value);
    }

    public string? UtilityStatusMessage
    {
        get => _utilityStatusMessage;
        private set => SetProperty(ref _utilityStatusMessage, value);
    }

    public bool IsUtilityBusy
    {
        get => _isUtilityBusy;
        private set
        {
            if (SetProperty(ref _isUtilityBusy, value))
            {
                PreviewBulkRenameCommand.NotifyCanExecuteChanged();
                ExecuteBulkRenameCommand.NotifyCanExecuteChanged();
                UndoBulkRenameCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public string UtilityFolderDisplay => HasSelectedFolder
        ? SelectedFolderPath
        : "No folder selected yet — choose one to use the Power Tools.";

    public string BulkRenamePrefix
    {
        get => _bulkRenamePrefix;
        set => SetProperty(ref _bulkRenamePrefix, value ?? string.Empty);
    }

    public string BulkRenameSuffix
    {
        get => _bulkRenameSuffix;
        set => SetProperty(ref _bulkRenameSuffix, value ?? string.Empty);
    }

    public string BulkRenameFindText
    {
        get => _bulkRenameFindText;
        set => SetProperty(ref _bulkRenameFindText, value ?? string.Empty);
    }

    public string BulkRenameReplaceText
    {
        get => _bulkRenameReplaceText;
        set => SetProperty(ref _bulkRenameReplaceText, value ?? string.Empty);
    }

    public string BulkRenameExtensionFilter
    {
        get => _bulkRenameExtensionFilter;
        set => SetProperty(ref _bulkRenameExtensionFilter, value ?? string.Empty);
    }

    public BulkRenameCaseMode BulkRenameCaseMode
    {
        get => _bulkRenameCaseMode;
        set => SetProperty(ref _bulkRenameCaseMode, value);
    }

    public BulkRenameNumberingMode BulkRenameNumberingMode
    {
        get => _bulkRenameNumberingMode;
        set => SetProperty(ref _bulkRenameNumberingMode, value);
    }

    public BulkRenamePlan? BulkRenamePlan
    {
        get => _bulkRenamePlan;
        private set
        {
            if (SetProperty(ref _bulkRenamePlan, value))
            {
                OnPropertyChanged(nameof(BulkRenameItems));
                OnPropertyChanged(nameof(BulkRenameSummary));
                ExecuteBulkRenameCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public IReadOnlyList<BulkRenamePreviewItem> BulkRenameItems => BulkRenamePlan?.Items ?? [];

    public string BulkRenameSummary => BulkRenamePlan switch
    {
        null => "Build a preview first. Nothing is renamed until you confirm the plan.",
        { ConflictCount: > 0 } plan => $"{plan.ConflictCount} conflict(s) must be resolved before renaming. {plan.RenameCount} file(s) are otherwise ready.",
        { RenameCount: 0 } => "No file names would change with the current options.",
        var plan => $"{plan.RenameCount} file(s) ready to rename, {plan.UnchangedCount} unchanged. A journal entry is recorded for Undo."
    };

    public int LargeFileThresholdMb
    {
        get => _largeFileThresholdMb;
        set => SetProperty(ref _largeFileThresholdMb, Math.Clamp(value, 1, 102400));
    }

    public IReadOnlyList<LargeFileItem> LargeFiles
    {
        get => _largeFiles;
        private set
        {
            if (SetProperty(ref _largeFiles, value))
            {
                OnPropertyChanged(nameof(HasLargeFiles));
            }
        }
    }

    public bool HasLargeFiles => LargeFiles.Count > 0;

    public IReadOnlyList<DuplicateFileEntry> DuplicateFiles
    {
        get => _duplicateFiles;
        private set
        {
            if (SetProperty(ref _duplicateFiles, value))
            {
                OnPropertyChanged(nameof(HasDuplicateFiles));
            }
        }
    }

    public bool HasDuplicateFiles => DuplicateFiles.Count > 0;

    public IReadOnlyList<EmptyFolderCleanupOutcome> EmptyFolderOutcomes
    {
        get => _emptyFolderOutcomes;
        private set
        {
            if (SetProperty(ref _emptyFolderOutcomes, value))
            {
                OnPropertyChanged(nameof(HasEmptyFolderOutcomes));
            }
        }
    }

    public bool HasEmptyFolderOutcomes => EmptyFolderOutcomes.Count > 0;

    public IReadOnlyList<FileIntegrityItem> IntegrityItems
    {
        get => _integrityItems;
        private set
        {
            if (SetProperty(ref _integrityItems, value))
            {
                OnPropertyChanged(nameof(HasIntegrityItems));
            }
        }
    }

    public bool HasIntegrityItems => IntegrityItems.Count > 0;

    public IReadOnlyList<WatchFolderConfig> WatchConfigs => _settings.WatchConfigs.ToList();

    public IReadOnlyList<BatchJobPlanItem> BatchJobs => BatchPreviewPlan?.Jobs ?? [];

    public async Task InitializeAsync()
    {
        _settings = await _settingsService.LoadAsync();

        _suppressOutdatedFlag = true;
        try
        {
            SelectedOperationMode = _settings.DefaultOperationMode;
            SelectedCollisionPolicy = _settings.DefaultCollisionPolicy;
            IncludeSubfolders = _settings.IncludeSubfoldersByDefault;
            DetectDuplicates = _settings.DetectDuplicatesByDefault;
        }
        finally
        {
            _suppressOutdatedFlag = false;
        }

        LoadSettingsIntoEditor(_settings);
        ThemeManager.ApplyTheme(_settings.Theme);
        SyncRecentFolders();

        _isSchedulerEnabled = _settings.ScheduleConfig.IsEnabled;
        _schedulerIntervalMinutes = Math.Clamp(_settings.ScheduleConfig.IntervalMinutes, 1, 10080);
        _schedulerUseQuietHours = _settings.ScheduleConfig.UseQuietHours;
        _schedulerQuietStartHour = Math.Clamp(_settings.ScheduleConfig.QuietHoursStartHour, 0, 23);
        _schedulerQuietEndHour = Math.Clamp(_settings.ScheduleConfig.QuietHoursEndHour, 0, 23);
        _schedulerActionMode = _settings.ScheduleConfig.ActionMode;
        _schedulerCollisionPolicy = _settings.ScheduleConfig.CollisionPolicy == CollisionPolicy.Replace
            ? CollisionPolicy.Rename
            : _settings.ScheduleConfig.CollisionPolicy;
        _schedulerIncludeSubfolders = _settings.ScheduleConfig.IncludeSubfolders;
        _schedulerMinimumFileAgeMinutes = Math.Clamp(_settings.ScheduleConfig.MinimumFileAgeMinutes, 0, 10080);
        _schedulerRunOnStartup = _settings.ScheduleConfig.RunOnStartup;
        _schedulerNotifyOnCompletion = _settings.ScheduleConfig.NotifyOnCompletion;
        _startWithWindows = _settings.StartWithWindows || WindowsStartupService.IsEnabled();
        _startMinimizedToTray = _settings.StartMinimizedToTray;
        _minimizeToTrayOnClose = _settings.MinimizeToTrayOnClose;
        _showTrayNotifications = _settings.ShowTrayNotifications;
        _scheduleService.UpdateConfig(
            _settings.ScheduleConfig,
            _settings.CategoryRules,
            _settings.AdvancedRules,
            _settingsService.AppDataDirectory);
        OnPropertyChanged(nameof(IsSchedulerEnabled));
        OnPropertyChanged(nameof(SchedulerIntervalMinutes));
        OnPropertyChanged(nameof(SchedulerUseQuietHours));
        OnPropertyChanged(nameof(SchedulerQuietStartHour));
        OnPropertyChanged(nameof(SchedulerQuietEndHour));
        OnPropertyChanged(nameof(SchedulerActionMode));
        OnPropertyChanged(nameof(IsAutoOrganizeMode));
        OnPropertyChanged(nameof(AutomationModeLabel));
        OnPropertyChanged(nameof(SchedulerCollisionPolicy));
        OnPropertyChanged(nameof(SchedulerIncludeSubfolders));
        OnPropertyChanged(nameof(SchedulerMinimumFileAgeMinutes));
        OnPropertyChanged(nameof(SchedulerRunOnStartup));
        OnPropertyChanged(nameof(SchedulerNotifyOnCompletion));
        OnPropertyChanged(nameof(AutomationFolders));
        OnPropertyChanged(nameof(AutomationFolderCount));
        OnPropertyChanged(nameof(StartWithWindows));
        OnPropertyChanged(nameof(StartMinimizedToTray));
        OnPropertyChanged(nameof(MinimizeToTrayOnClose));
        OnPropertyChanged(nameof(ShowTrayNotifications));

        // Restore visible watch folders from the previous session. Files are
        // still queued for review; restoring a watcher never moves anything.
        foreach (var config in _settings.WatchConfigs.Where(c => c.IsActive && Directory.Exists(c.FolderPath)))
        {
            try
            {
                _watchService.StartWatch(config);
            }
            catch (Exception ex)
            {
                WatchStatusMessage = $"Could not restore watch for '{config.FolderPath}': {ex.Message}";
            }
        }

        NotifyProfileStateChanged();
        NotifyWatchStateChanged();
        NotifySchedulerStateChanged();
        await RefreshJournalAndUndoStateAsync();
    }

    public async Task HandleDroppedPathsAsync(IReadOnlyList<string>? droppedPaths)
    {
        if (droppedPaths is null || droppedPaths.Count == 0 || IsScanning || IsExecuting)
        {
            return;
        }

        if (droppedPaths.Count > 1)
        {
            var folders = droppedPaths.Where(Directory.Exists).ToList();
            if (folders.Count == droppedPaths.Count)
            {
                foreach (var folder in folders)
                {
                    await AddAutomationFolderPathAsync(folder, saveAfterEach: false);
                }

                await SaveAutomationSettingsAsync();
                CurrentSection = NavigationSection.Automation;
                SchedulerStatusMessage =
                    $"{folders.Count} folder(s) added to Automation. Review the interval and mode, then enable automation when ready. Nothing was organized yet.";
                return;
            }

            FolderStatusError = "Multiple items were dropped.";
            FolderStatusGuidance = "Drop one folder for Preview, or drop multiple folders to add them to Automation.";
            return;
        }

        var path = droppedPaths[0];
        if (File.Exists(path) && !Directory.Exists(path))
        {
            FolderStatusError = "That item is an individual file rather than a folder.";
            FolderStatusGuidance = "Drop a folder (such as Downloads or a project folder), or click Choose Folder.";
            return;
        }

        await SelectFolderAndPreviewAsync(path);
    }

    public async Task SelectFolderAndPreviewAsync(string? folderPath)
    {
        FolderStatusError = null;
        FolderStatusGuidance = null;

        var validation = PathSafetyGuard.ValidateSourceFolder(folderPath, _settingsService.AppDataDirectory);
        if (!validation.IsValid || validation.NormalizedPath is null)
        {
            FolderStatusError = validation.ErrorMessage;
            FolderStatusGuidance = validation.RecoveryGuidance;
            return;
        }

        SelectedFolderPath = validation.NormalizedPath;
        SettingsService.RecordRecentFolder(_settings, validation.NormalizedPath);
        SyncRecentFolders();

        try
        {
            await _settingsService.SaveAsync(_settings);
        }
        catch
        {
            // Non-critical recent-folder persistence.
        }

        CurrentSection = NavigationSection.Preview;
        await RunPreviewAsync();
    }

    private async Task ChooseFolderAndPreviewAsync()
    {
        var initial = HasSelectedFolder ? SelectedFolderPath : _settings.RecentFolders.FirstOrDefault();
        var picked = _dialogService.PickFolder(initial);
        if (string.IsNullOrWhiteSpace(picked))
        {
            return;
        }

        await SelectFolderAndPreviewAsync(picked);
    }

    public async Task RunPreviewAsync()
    {
        if (!HasSelectedFolder || IsScanning || IsExecuting)
        {
            return;
        }

        FolderStatusError = null;
        FolderStatusGuidance = null;

        var validation = PathSafetyGuard.ValidateSourceFolder(SelectedFolderPath, _settingsService.AppDataDirectory);
        if (!validation.IsValid || validation.NormalizedPath is null)
        {
            FolderStatusError = validation.ErrorMessage;
            FolderStatusGuidance = validation.RecoveryGuidance;
            return;
        }

        _scanCts?.Dispose();
        _scanCts = new CancellationTokenSource();

        IsScanning = true;
        ScanDiscoveredCount = 0;
        ScanStatusMessage = "Scanning folder safely (read-only preview)...";

        try
        {
            var options = new ScanOptions
            {
                SourceFolderPath = validation.NormalizedPath,
                IncludeSubfolders = IncludeSubfolders,
                OperationMode = SelectedOperationMode,
                CollisionPolicy = SelectedCollisionPolicy,
                DetectDuplicates = DetectDuplicates,
                OrganizeUnmatchedToOther = _settings.OrganizeUnmatchedToOther,
                SkipHiddenAndSystemFiles = _settings.SkipHiddenAndSystemFiles,
                CategoryRules = _settings.CategoryRules.Select(r => r.Clone()).ToList(),
                AdvancedRules = _settings.AdvancedRules.Select(r => r.Clone()).ToList(),
                ProtectedAppDataPath = _settingsService.AppDataDirectory
            };

            var progress = new Progress<ScanProgress>(report =>
            {
                ScanStatusMessage = report.Phase;
                ScanDiscoveredCount = report.FilesDiscovered;
            });

            var plan = await _planner.BuildPreviewPlanAsync(options, progress, _scanCts.Token);
            CurrentPlan = plan;
            IsPreviewOutdated = false;
            ExplicitReplaceConfirmed = false;

            RebuildFilterDropdownOptions(plan);
            ApplyPreviewFilters();
            ScanStatusMessage = $"Preview complete: {plan.TotalScannedCount} file(s) inspected. No files were changed.";
        }
        catch (OperationCanceledException)
        {
            ScanStatusMessage = "Preview scan cancelled. No files were changed.";
        }
        catch (Exception ex)
        {
            var classified = ErrorClassifier.Classify(ex);
            FolderStatusError = ex is InvalidOperationException ? ex.Message : classified.FriendlyMessage;
            FolderStatusGuidance = classified.RecoveryGuidance;
            ScanStatusMessage = "Preview scan stopped due to an error.";
        }
        finally
        {
            IsScanning = false;
        }
    }

    private void ProceedToReview()
    {
        if (!HasPlan || IsPreviewOutdated || ActionableCount == 0)
        {
            return;
        }

        ExplicitReplaceConfirmed = false;
        CurrentSection = NavigationSection.ReviewAndOrganize;
    }

    private bool CanStartOrganization()
    {
        if (IsExecuting || IsScanning || IsAutomationRunning || CurrentPlan is null || IsPreviewOutdated || CurrentPlan.ActionableCount == 0)
        {
            return false;
        }

        if (CurrentPlan.Options.CollisionPolicy == CollisionPolicy.Replace && !ExplicitReplaceConfirmed)
        {
            return false;
        }

        return true;
    }

    private async Task ExecutePlanAsync()
    {
        if (!CanStartOrganization() || CurrentPlan is null)
        {
            return;
        }

        _executionCts?.Dispose();
        _executionCts = new CancellationTokenSource();

        IsExecuting = true;
        ExecutionPercent = 0;
        ExecutionProcessed = 0;
        ExecutionTotal = CurrentPlan.ActionableCount;
        ExecutionSucceeded = 0;
        ExecutionSkipped = CurrentPlan.SkippedCount;
        ExecutionFailed = 0;
        ExecutionCurrentActivity = "Starting file organization...";
        CsvExportStatusMessage = null;
        LatestUndoResult = null;

        try
        {
            var request = new ExecutionRequest
            {
                Plan = CurrentPlan,
                ExplicitReplaceConfirmationGranted = ExplicitReplaceConfirmed
            };

            var progress = new Progress<ExecutionProgress>(report =>
            {
                ExecutionProcessed = report.ProcessedCount;
                ExecutionTotal = report.TotalCount;
                ExecutionSucceeded = report.SucceededCount;
                ExecutionSkipped = report.SkippedCount;
                ExecutionFailed = report.FailedCount;
                ExecutionPercent = report.PercentComplete;
                ExecutionCurrentActivity = report.CurrentActivity;
            });

            var resultEntry = await _executor.ExecuteAsync(request, progress, _executionCts.Token);
            LatestJournalEntry = resultEntry;
            SelectedResultFilter = resultEntry.FailedCount > 0
                ? ResultOutcomeFilter.Failed
                : ResultOutcomeFilter.All;

            IsPreviewOutdated = true;
            await RefreshJournalAndUndoStateAsync();
            CurrentSection = NavigationSection.ResultsAndUndo;
        }
        catch (Exception ex)
        {
            FolderStatusError = ex.Message;
            FolderStatusGuidance = "Review your settings and run a fresh Preview before trying again.";
        }
        finally
        {
            IsExecuting = false;
        }
    }

    private async Task ExportCsvReportAsync()
    {
        if (LatestJournalEntry is null)
        {
            return;
        }

        var suggestedName = $"FileOrganizerPro-Report-{LatestJournalEntry.StartedAtUtc:yyyyMMdd-HHmmss}.csv";
        var targetPath = _dialogService.PickSaveCsvPath(suggestedName);
        if (string.IsNullOrWhiteSpace(targetPath))
        {
            return;
        }

        try
        {
            await CsvReportExporter.ExportOperationReportAsync(LatestJournalEntry, targetPath);
            CsvExportStatusMessage = $"Saved report to {targetPath}";
        }
        catch (Exception ex)
        {
            var classified = ErrorClassifier.Classify(ex);
            CsvExportStatusMessage = $"Could not save report: {classified.FriendlyMessage}";
        }
    }

    private async Task UndoLastOperationAsync()
    {
        if (!UndoEligibility.CanUndo || IsUndoing || IsExecuting)
        {
            return;
        }

        var promptMessage = UndoEligibility.PartialUndoWarning is not null
            ? $"{UndoEligibility.PartialUndoWarning}\n\nDo you want to restore the reversible moved files now?"
            : $"Restore {UndoEligibility.ReversibleCount} moved file(s) in '{UndoEligibility.SourceFolderPath}' back to their original locations?";

        if (!_dialogService.Confirm("Confirm Safe Undo", promptMessage))
        {
            return;
        }

        IsUndoing = true;
        try
        {
            var result = await _undoService.UndoLatestOperationAsync();
            LatestUndoResult = result;
            IsPreviewOutdated = true;
            await RefreshJournalAndUndoStateAsync();
            CurrentSection = NavigationSection.ResultsAndUndo;
        }
        finally
        {
            IsUndoing = false;
        }
    }

    private async Task RefreshJournalAndUndoStateAsync()
    {
        LatestJournalEntry = await _journalService.GetLatestEntryAsync();
        ActivityEvents = await _journalService.GetActivityEventsAsync();
        UndoEligibility = await _undoService.EvaluateLatestUndoEligibilityAsync();
    }

    private void RebuildFilterDropdownOptions(OrganizationPlan plan)
    {
        AvailableCategories.Clear();
        AvailableCategories.Add("All");
        foreach (var cat in plan.Items
            .Select(i => i.CategoryName)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase))
        {
            AvailableCategories.Add(cat);
        }

        AvailableExtensions.Clear();
        AvailableExtensions.Add("All");
        foreach (var ext in plan.Items
            .Select(i => i.Extension)
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(e => e, StringComparer.OrdinalIgnoreCase))
        {
            AvailableExtensions.Add(ext);
        }

        if (!AvailableCategories.Contains(SelectedCategoryFilter))
        {
            _selectedCategoryFilter = "All";
            OnPropertyChanged(nameof(SelectedCategoryFilter));
        }

        if (!AvailableExtensions.Contains(SelectedExtensionFilter))
        {
            _selectedExtensionFilter = "All";
            OnPropertyChanged(nameof(SelectedExtensionFilter));
        }
    }

    public void ApplyPreviewFilters()
    {
        if (CurrentPlan is null)
        {
            FilteredPreviewItems = [];
            return;
        }

        var criteria = new PreviewFilterCriteria
        {
            SearchQuery = SearchQuery,
            CategoryFilter = SelectedCategoryFilter,
            ExtensionFilter = SelectedExtensionFilter,
            SizePreset = SelectedSizePreset,
            DatePreset = SelectedDatePreset,
            QuickScope = SelectedQuickScope,
            SortField = SelectedSortField,
            SortDescending = SortDescending
        };

        FilteredPreviewItems = PreviewQueryService.Apply(CurrentPlan.Items, criteria);
    }

    public void ResetFilters()
    {
        _searchQuery = string.Empty;
        _selectedCategoryFilter = "All";
        _selectedExtensionFilter = "All";
        _selectedSizePreset = SizeFilterPreset.AnySize;
        _selectedDatePreset = DateFilterPreset.AnyTime;
        _selectedQuickScope = PreviewQuickScope.AllFiles;
        _selectedSortField = PreviewSortField.FileName;
        _sortDescending = false;

        OnPropertyChanged(nameof(SearchQuery));
        OnPropertyChanged(nameof(SelectedCategoryFilter));
        OnPropertyChanged(nameof(SelectedExtensionFilter));
        OnPropertyChanged(nameof(SelectedSizePreset));
        OnPropertyChanged(nameof(SelectedDatePreset));
        OnPropertyChanged(nameof(SelectedQuickScope));
        OnPropertyChanged(nameof(SelectedSortField));
        OnPropertyChanged(nameof(SortDescending));
        OnPropertyChanged(nameof(SortDirectionLabel));

        ApplyPreviewFilters();
    }

    private void ApplyResultFilter()
    {
        if (LatestJournalEntry is null)
        {
            FilteredResultRecords = [];
            return;
        }

        IEnumerable<FileOperationRecord> records = LatestJournalEntry.Records;
        records = SelectedResultFilter switch
        {
            ResultOutcomeFilter.Succeeded => records.Where(r => r.Outcome == ExecutionOutcomeStatus.Succeeded),
            ResultOutcomeFilter.Failed => records.Where(r => r.Outcome == ExecutionOutcomeStatus.Failed),
            ResultOutcomeFilter.Skipped => records.Where(r => r.Outcome == ExecutionOutcomeStatus.Skipped),
            ResultOutcomeFilter.Cancelled => records.Where(r => r.Outcome == ExecutionOutcomeStatus.Cancelled),
            _ => records
        };

        FilteredResultRecords = records.ToList();
    }

    private void MarkPreviewOutdatedIfNeeded()
    {
        if (_suppressOutdatedFlag || CurrentPlan is null)
        {
            return;
        }

        IsPreviewOutdated = true;
    }

    private void LoadSettingsIntoEditor(AppSettings settings)
    {
        _settingsTheme = settings.Theme;
        _settingsDefaultMode = settings.DefaultOperationMode;
        _settingsDefaultCollision = settings.DefaultCollisionPolicy;
        _settingsIncludeSubfoldersDefault = settings.IncludeSubfoldersByDefault;
        _settingsDetectDuplicatesDefault = settings.DetectDuplicatesByDefault;
        _settingsOrganizeUnmatchedToOther = settings.OrganizeUnmatchedToOther;
        _settingsSkipHiddenAndSystem = settings.SkipHiddenAndSystemFiles;

        OnPropertyChanged(nameof(SettingsTheme));
        OnPropertyChanged(nameof(SettingsDefaultMode));
        OnPropertyChanged(nameof(SettingsDefaultCollision));
        OnPropertyChanged(nameof(SettingsIncludeSubfoldersDefault));
        OnPropertyChanged(nameof(SettingsDetectDuplicatesDefault));
        OnPropertyChanged(nameof(SettingsOrganizeUnmatchedToOther));
        OnPropertyChanged(nameof(SettingsSkipHiddenAndSystem));

        EditableRules.Clear();
        foreach (var rule in settings.CategoryRules)
        {
            EditableRules.Add(new EditableRuleViewModel(rule));
        }

        OnPropertyChanged(nameof(CategoryRuleCount));
        OnPropertyChanged(nameof(ThemeToggleLabel));
    }

    private void AddCustomCategoryRule()
    {
        SettingsErrorMessage = null;
        SettingsSuccessMessage = null;

        var index = EditableRules.Count;
        var insertAt = Math.Max(0, EditableRules.Count - 1);
        var custom = new CategoryRule
        {
            CategoryName = $"Custom {index}",
            DestinationFolderName = $"Custom {index}",
            BadgeKey = "Custom",
            IsEnabled = true,
            Extensions = [".custom"]
        };

        EditableRules.Insert(insertAt, new EditableRuleViewModel(custom));
        OnPropertyChanged(nameof(CategoryRuleCount));
    }

    private void ResetRulesToDefaults()
    {
        if (!_dialogService.Confirm(
            "Reset Category Rules",
            "Restore the default file categories, extensions, and destination folder names?"))
        {
            return;
        }

        EditableRules.Clear();
        foreach (var rule in DefaultRulesProvider.CreateDefaultRules())
        {
            EditableRules.Add(new EditableRuleViewModel(rule));
        }

        SettingsErrorMessage = null;
        OnPropertyChanged(nameof(CategoryRuleCount));
        SettingsSuccessMessage = "Default category rules restored. Click Save Settings to keep changes.";
    }

    private async Task SaveSettingsAsync()
    {
        SettingsErrorMessage = null;
        SettingsSuccessMessage = null;

        var candidateRules = EditableRules.Select(r => r.ToCategoryRule()).ToList();
        var validation = RuleValidator.ValidateRules(candidateRules);
        if (!validation.IsValid)
        {
            SettingsErrorMessage = string.Join(" ", validation.Errors);
            return;
        }

        _settings.Theme = SettingsTheme;
        _settings.DefaultOperationMode = SettingsDefaultMode;
        _settings.DefaultCollisionPolicy = SettingsDefaultCollision;
        _settings.IncludeSubfoldersByDefault = SettingsIncludeSubfoldersDefault;
        _settings.DetectDuplicatesByDefault = SettingsDetectDuplicatesDefault;
        _settings.OrganizeUnmatchedToOther = SettingsOrganizeUnmatchedToOther;
        _settings.SkipHiddenAndSystemFiles = SettingsSkipHiddenAndSystem;
        _settings.CategoryRules = candidateRules;
        var priority = 10;
        _settings.AdvancedRules = candidateRules.Select(rule =>
        {
            var advanced = AdvancedOrganizationRule.FromCategoryRule(rule, priority);
            priority += 10;
            return advanced;
        }).ToList();
        _scheduleService.UpdateConfig(
            _settings.ScheduleConfig,
            _settings.CategoryRules,
            _settings.AdvancedRules,
            _settingsService.AppDataDirectory);
        OnPropertyChanged(nameof(CategoryRuleCount));

        try
        {
            await _settingsService.SaveAsync(_settings);
            ThemeManager.ApplyTheme(_settings.Theme);
            MarkPreviewOutdatedIfNeeded();
            SettingsSuccessMessage = "Settings saved locally. Run Refresh Preview to apply updated rules to any open folder.";
        }
        catch (Exception ex)
        {
            SettingsErrorMessage = ex.Message;
        }
    }

    private void SyncRecentFolders()
    {
        RecentFolders.Clear();
        foreach (var folder in _settings.RecentFolders.Where(Directory.Exists))
        {
            RecentFolders.Add(folder);
        }

        OnPropertyChanged(nameof(RecentFolderCount));
    }

    private void NotifyProfileStateChanged()
    {
        OnPropertyChanged(nameof(Profiles));
        OnPropertyChanged(nameof(PinnedProfiles));
        OnPropertyChanged(nameof(ProfileCount));
        OnPropertyChanged(nameof(PinnedProfileCount));
    }

    private void NotifyWatchStateChanged()
    {
        OnPropertyChanged(nameof(WatchStatus));
        OnPropertyChanged(nameof(WatchQueue));
        OnPropertyChanged(nameof(WatchConfigs));
        OnPropertyChanged(nameof(ActiveWatchCount));
        OnPropertyChanged(nameof(WatchQueueCount));
    }

    private void NotifySchedulerStateChanged()
    {
        OnPropertyChanged(nameof(ScheduleStatus));
        OnPropertyChanged(nameof(SchedulerSummary));
    }

    private async Task ToggleThemeAsync()
    {
        SettingsTheme = SettingsTheme == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark;
        _settings.Theme = SettingsTheme;
        try
        {
            await _settingsService.SaveAsync(_settings);
        }
        catch
        {
            // Theme still applies for this session if persistence fails.
        }
    }

    // V2: Profile management

    private async Task CreateProfileAsync()
    {
        ProfileErrorMessage = null;
        ProfileSuccessMessage = null;

        if (string.IsNullOrWhiteSpace(NewProfileName))
        {
            ProfileErrorMessage = "Please enter a profile name.";
            return;
        }

        if (_settings.Profiles.Any(p => string.Equals(p.Name, NewProfileName, StringComparison.OrdinalIgnoreCase)))
        {
            ProfileErrorMessage = "A profile with this name already exists.";
            return;
        }

        var profile = new OrganizationProfile
        {
            Name = NewProfileName,
            Description = NewProfileDescription,
            SourceFolderPath = SelectedFolderPath,
            OperationMode = SelectedOperationMode,
            CollisionPolicy = SelectedCollisionPolicy,
            IncludeSubfolders = IncludeSubfolders,
            DetectDuplicates = DetectDuplicates,
            OrganizeUnmatchedToOther = _settings.OrganizeUnmatchedToOther,
            SkipHiddenAndSystemFiles = _settings.SkipHiddenAndSystemFiles,
            AutoOrganizeInWatchMode = false,
            Rules = _settings.AdvancedRules.Select(r => r.Clone()).ToList()
        };

        _settings.Profiles.Add(profile);
        ProfileSuccessMessage = $"Profile '{NewProfileName}' created.";
        NewProfileName = string.Empty;
        NewProfileDescription = string.Empty;
        NotifyProfileStateChanged();

        try
        {
            await _settingsService.SaveAsync(_settings);
        }
        catch (Exception ex)
        {
            ProfileErrorMessage = ex.Message;
        }
    }

    private async Task ExportProfileAsync(string? profileId)
    {
        ProfileErrorMessage = null;
        ProfileSuccessMessage = null;

        if (string.IsNullOrWhiteSpace(profileId))
        {
            ProfileErrorMessage = "No profile selected for export.";
            return;
        }

        var profile = _settings.Profiles.FirstOrDefault(p => p.Id == profileId);
        if (profile is null)
        {
            ProfileErrorMessage = "Profile not found.";
            return;
        }

        var suggestedName = $"FOP-Profile-{profile.Name.Replace(' ', '-')}.fopprofile.json";
        var targetPath = _dialogService.PickSaveCsvPath(suggestedName);
        if (string.IsNullOrWhiteSpace(targetPath))
        {
            return;
        }

        try
        {
            var result = _profileService.ExportProfile(profile, targetPath);
            if (result.IsValid)
            {
                ProfileSuccessMessage = $"Profile exported to {targetPath}";
            }
            else
            {
                ProfileErrorMessage = result.ErrorMessage;
            }
        }
        catch (Exception ex)
        {
            ProfileErrorMessage = ex.Message;
        }
    }

    private async Task ImportProfileAsync()
    {
        ProfileErrorMessage = null;
        ProfileSuccessMessage = null;

        var selectedPath = _dialogService.PickOpenFile("Profile files (*.fopprofile.json)|*.fopprofile.json|All files (*.*)|*.*");
        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            return;
        }

        try
        {
            var result = _profileService.ImportProfile(selectedPath);
            if (result.IsValid && result.Profile is not null)
            {
                _settings.Profiles.Add(result.Profile);
                ProfileSuccessMessage = $"Profile '{result.Profile.Name}' imported. Auto-organize is off by default.";
                NotifyProfileStateChanged();

                await _settingsService.SaveAsync(_settings);
            }
            else
            {
                ProfileErrorMessage = result.ErrorMessage;
            }
        }
        catch (Exception ex)
        {
            ProfileErrorMessage = ex.Message;
        }
    }

    private async Task DeleteProfileAsync(string? profileId)
    {
        ProfileErrorMessage = null;
        ProfileSuccessMessage = null;

        if (string.IsNullOrWhiteSpace(profileId))
        {
            return;
        }

        var profile = _settings.Profiles.FirstOrDefault(p => p.Id == profileId);
        if (profile is null)
        {
            return;
        }

        if (!_dialogService.Confirm("Delete Profile", $"Delete the profile '{profile.Name}'?"))
        {
            return;
        }

        _settings.Profiles.Remove(profile);
        NotifyProfileStateChanged();

        try
        {
            await _settingsService.SaveAsync(_settings);
            ProfileSuccessMessage = $"Profile '{profile.Name}' deleted.";
        }
        catch (Exception ex)
        {
            ProfileErrorMessage = ex.Message;
        }
    }

    private async Task TogglePinProfileAsync(string? profileId)
    {
        if (string.IsNullOrWhiteSpace(profileId))
        {
            return;
        }

        var profile = _settings.Profiles.FirstOrDefault(p => p.Id == profileId);
        if (profile is null)
        {
            return;
        }

        profile.IsPinned = !profile.IsPinned;
        NotifyProfileStateChanged();
        try
        {
            await _settingsService.SaveAsync(_settings);
        }
        catch (Exception ex)
        {
            ProfileErrorMessage = ex.Message;
        }
    }

    private async Task ApplyProfileAsync(string? profileId)
    {
        ProfileErrorMessage = null;
        ProfileSuccessMessage = null;

        var profile = _settings.Profiles.FirstOrDefault(p => p.Id == profileId);
        if (profile is null)
        {
            ProfileErrorMessage = "Profile not found.";
            return;
        }

        _suppressOutdatedFlag = true;
        try
        {
            SelectedOperationMode = profile.OperationMode;
            SelectedCollisionPolicy = profile.CollisionPolicy;
            IncludeSubfolders = profile.IncludeSubfolders;
            DetectDuplicates = profile.DetectDuplicates;
        }
        finally
        {
            _suppressOutdatedFlag = false;
        }

        _settings.OrganizeUnmatchedToOther = profile.OrganizeUnmatchedToOther;
        _settings.SkipHiddenAndSystemFiles = profile.SkipHiddenAndSystemFiles;
        if (profile.Rules.Count > 0)
        {
            _settings.AdvancedRules = profile.Rules.Select(r => r.Clone()).ToList();
        }

        ProfileSuccessMessage = $"Profile '{profile.Name}' applied. Preview first — no files have been changed.";

        var folder = !string.IsNullOrWhiteSpace(profile.SourceFolderPath)
            ? profile.SourceFolderPath
            : SelectedFolderPath;
        if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder))
        {
            await SelectFolderAndPreviewAsync(folder);
        }
        else
        {
            CurrentSection = NavigationSection.Home;
        }
    }

    // V2: Batch

    private async Task GenerateBatchPreviewAsync()
    {
        BatchStatusMessage = null;

        var selectedFolders = AutomationFolders.Where(Directory.Exists).ToList();
        if (selectedFolders.Count == 0)
        {
            selectedFolders = _settings.RecentFolders.Where(Directory.Exists).ToList();
        }

        if (selectedFolders.Count == 0)
        {
            BatchStatusMessage = "Add at least one Automation folder, or preview a folder first so it appears in Recent Folders.";
            return;
        }

        var profile = _settings.Profiles.FirstOrDefault() ?? DefaultRulesProvider.CreateDefaultProfiles().First();
        var plan = await _batchService.BuildBatchPreviewAsync(
            profile,
            selectedFolders,
            protectedAppDataPath: _settingsService.AppDataDirectory);

        BatchPreviewPlan = plan;
        IsBatchPreviewVisible = true;

        if (plan.HasAnySafetyError)
        {
            BatchStatusMessage = $"{plan.SafetyErrorJobsCount} folder(s) have safety errors and are blocked.";
        }
        else if (!plan.CanStartBatch)
        {
            BatchStatusMessage = "No files are ready to organize in the selected folders.";
        }
    }

    private async Task ExecuteBatchAsync()
    {
        BatchStatusMessage = null;

        if (BatchPreviewPlan is null || !BatchPreviewPlan.CanStartBatch)
        {
            BatchStatusMessage = "Batch cannot start. Resolve safety errors and ensure files are ready.";
            return;
        }

        if (BatchPreviewPlan.RequiresExplicitReplaceConfirmation)
        {
            if (!_dialogService.Confirm("Confirm Replace",
                "This batch will replace existing files. This action cannot be undone. Continue?"))
            {
                return;
            }
        }

        try
        {
            var summary = await _batchService.ExecuteBatchAsync(
                BatchPreviewPlan,
                explicitReplaceConfirmationGranted: true);

            BatchStatusMessage = summary.OverallSummary;
            await RefreshJournalAndUndoStateAsync();
        }
        catch (Exception ex)
        {
            BatchStatusMessage = ex.Message;
        }
    }

    // V2: Watch & Schedule

    private async Task StartWatchingAsync(string? folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            WatchStatusMessage = "Select a valid folder to watch.";
            return;
        }

        var validation = PathSafetyGuard.ValidateSourceFolder(
            folderPath,
            _settingsService.AppDataDirectory);
        if (!validation.IsValid || validation.NormalizedPath is null)
        {
            WatchStatusMessage = validation.ErrorMessage ?? "That folder cannot be watched safely.";
            return;
        }

        var profile = _settings.Profiles.FirstOrDefault(p => p.AutoOrganizeInWatchMode)
            ?? _settings.Profiles.FirstOrDefault();

        var config = new WatchFolderConfig
        {
            FolderPath = validation.NormalizedPath,
            ProfileId = profile?.Id ?? string.Empty,
            ProfileName = profile?.Name ?? "Default Profile",
            IsActive = true,
            AutoOrganizeOptIn = false
        };

        try
        {
            _watchService.StartWatch(config);
            _settings.WatchConfigs.RemoveAll(c =>
                string.Equals(c.FolderPath, config.FolderPath, StringComparison.OrdinalIgnoreCase));
            _settings.WatchConfigs.Add(config);
            await _settingsService.SaveAsync(_settings);
            WatchStatusMessage = $"Watching '{Path.GetFileName(config.FolderPath)}'. New files go to the review queue; nothing is moved automatically.";
            NotifyWatchStateChanged();
        }
        catch (Exception ex)
        {
            WatchStatusMessage = ex.Message;
        }
    }

    private async Task StopWatchingAsync(string? folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            return;
        }

        _watchService.StopWatch(folderPath);
        _settings.WatchConfigs.RemoveAll(c =>
            string.Equals(c.FolderPath, folderPath, StringComparison.OrdinalIgnoreCase));
        NotifyWatchStateChanged();
        WatchStatusMessage = $"Stopped watching '{Path.GetFileName(folderPath)}'.";

        try
        {
            await _settingsService.SaveAsync(_settings);
        }
        catch (Exception ex)
        {
            WatchStatusMessage = ex.Message;
        }
    }

    private void PauseWatching()
    {
        _watchService.Pause();
        WatchStatusMessage = "Watching paused. New files will not be queued until you resume.";
        NotifyWatchStateChanged();
    }

    private void ResumeWatching()
    {
        _watchService.Resume();
        WatchStatusMessage = "Watching resumed. New files will be queued for review.";
        NotifyWatchStateChanged();
    }

    private void ClearWatchQueue()
    {
        _watchService.ClearQueue();
        WatchStatusMessage = "Watch review queue cleared. No files were changed.";
        NotifyWatchStateChanged();
    }

    private void ToggleScheduler()
    {
        // The checkbox and Apply button are the primary controls. This command
        // remains for tray/menu use and flips the saved state immediately.
        IsSchedulerEnabled = !IsSchedulerEnabled;
        _ = ApplySchedulerSettingsAsync();
    }

    public async Task SetAutomationEnabledAsync(bool enabled)
    {
        IsSchedulerEnabled = enabled;
        await ApplySchedulerSettingsAsync();
    }

    private async Task ApplySchedulerSettingsAsync()
    {
        SchedulerStatusMessage = null;

        if (IsSchedulerEnabled && AutomationFolders.Count == 0)
        {
            SchedulerStatusMessage = "Add at least one folder before turning automation on.";
            IsSchedulerEnabled = false;
            return;
        }

        if (!ConfirmAutoOrganizeTransition())
        {
            SchedulerStatusMessage = "Auto-organize was not turned on.";
            return;
        }

        SyncSchedulerConfigFromEditor();
        _scheduleService.UpdateConfig(
            _settings.ScheduleConfig,
            _settings.CategoryRules,
            _settings.AdvancedRules,
            _settingsService.AppDataDirectory);
        NotifySchedulerStateChanged();

        try
        {
            await _settingsService.SaveAsync(_settings);
            SchedulerStatusMessage = IsSchedulerEnabled
                ? SchedulerActionMode == ScheduleActionMode.RunSafeNonOverwritingProfile
                    ? $"Auto-organize is on for {AutomationFolders.Count} folder(s), every {SchedulerIntervalMinutes} minute(s). Files are never overwritten."
                    : $"Review-only automation is on for {AutomationFolders.Count} folder(s), every {SchedulerIntervalMinutes} minute(s)."
                : "Automation is off. No folders will be organized automatically.";
        }
        catch (Exception ex)
        {
            SchedulerStatusMessage = ex.Message;
        }
    }

    private void SyncSchedulerConfigFromEditor()
    {
        var config = _settings.ScheduleConfig;
        config.IsEnabled = IsSchedulerEnabled;
        config.IntervalMinutes = Math.Clamp(SchedulerIntervalMinutes, 1, 10080);
        config.UseQuietHours = SchedulerUseQuietHours;
        config.QuietHoursStartHour = Math.Clamp(SchedulerQuietStartHour, 0, 23);
        config.QuietHoursEndHour = Math.Clamp(SchedulerQuietEndHour, 0, 23);
        config.ActionMode = SchedulerActionMode;
        config.CollisionPolicy = SchedulerCollisionPolicy == CollisionPolicy.Replace
            ? CollisionPolicy.Rename
            : SchedulerCollisionPolicy;
        config.IncludeSubfolders = SchedulerIncludeSubfolders;
        config.MinimumFileAgeMinutes = Math.Clamp(SchedulerMinimumFileAgeMinutes, 0, 10080);
        config.RunOnStartup = SchedulerRunOnStartup;
        config.NotifyOnCompletion = SchedulerNotifyOnCompletion;
        config.OrganizeUnmatchedToOther = _settings.OrganizeUnmatchedToOther;
        config.SkipHiddenAndSystemFiles = _settings.SkipHiddenAndSystemFiles;
        config.FolderPaths = config.EffectiveFolderPaths.ToList();
        config.FolderPath = config.FolderPaths.FirstOrDefault() ?? string.Empty;
    }

    /// <summary>
    /// Auto-organize moves files without a per-run review, so turning it on
    /// (or switching from review-only to auto-organize) always needs an
    /// explicit confirmation, whichever control triggered the save.
    /// </summary>
    private bool ConfirmAutoOrganizeTransition()
    {
        var needsConfirmation = IsSchedulerEnabled &&
            SchedulerActionMode == ScheduleActionMode.RunSafeNonOverwritingProfile &&
            (!_settings.ScheduleConfig.IsEnabled ||
             _settings.ScheduleConfig.ActionMode != ScheduleActionMode.RunSafeNonOverwritingProfile);
        if (!needsConfirmation)
        {
            return true;
        }

        if (_dialogService.Confirm(
                "Turn on auto-organize?",
                "File Organizer Pro will periodically move files in the selected folder(s) into category folders. It will never overwrite an existing file, recently modified files are left alone, and every run is recorded in the journal for Undo. Continue?"))
        {
            return true;
        }

        IsSchedulerEnabled = false;
        return false;
    }

    private async Task SaveAutomationSettingsAsync()
    {
        ConfirmAutoOrganizeTransition();
        SyncSchedulerConfigFromEditor();
        _scheduleService.UpdateConfig(
            _settings.ScheduleConfig,
            _settings.CategoryRules,
            _settings.AdvancedRules,
            _settingsService.AppDataDirectory);
        OnPropertyChanged(nameof(AutomationFolders));
        OnPropertyChanged(nameof(AutomationFolderCount));
        NotifySchedulerStateChanged();
        await _settingsService.SaveAsync(_settings);
    }

    private async Task AddAutomationFolderAsync()
    {
        var picked = _dialogService.PickFolder(
            HasSelectedFolder ? SelectedFolderPath : AutomationFolders.FirstOrDefault());
        if (!string.IsNullOrWhiteSpace(picked))
        {
            await AddAutomationFolderPathAsync(picked);
        }
    }

    private async Task AddAutomationFolderPathAsync(
        string? folderPath,
        bool saveAfterEach = true)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            SchedulerStatusMessage = "Choose an existing folder to add to Automation.";
            return;
        }

        var validation = PathSafetyGuard.ValidateSourceFolder(
            folderPath,
            _settingsService.AppDataDirectory);
        if (!validation.IsValid || validation.NormalizedPath is null)
        {
            SchedulerStatusMessage = validation.ErrorMessage ?? "That folder cannot be automated safely.";
            return;
        }

        var folders = _settings.ScheduleConfig.EffectiveFolderPaths.ToList();
        if (!folders.Contains(validation.NormalizedPath, StringComparer.OrdinalIgnoreCase))
        {
            folders.Add(validation.NormalizedPath);
        }

        _settings.ScheduleConfig.FolderPaths = folders;
        _settings.ScheduleConfig.FolderPath = folders.FirstOrDefault() ?? string.Empty;
        OnPropertyChanged(nameof(AutomationFolders));
        OnPropertyChanged(nameof(AutomationFolderCount));

        if (saveAfterEach)
        {
            await SaveAutomationSettingsAsync();
            SchedulerStatusMessage =
                $"'{Path.GetFileName(validation.NormalizedPath)}' added. {folders.Count} folder(s) are selected for automation.";
        }
    }

    private async Task RemoveAutomationFolderAsync(string? folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            return;
        }

        _settings.ScheduleConfig.FolderPaths = _settings.ScheduleConfig.EffectiveFolderPaths
            .Where(f => !string.Equals(f, folderPath, StringComparison.OrdinalIgnoreCase))
            .ToList();
        _settings.ScheduleConfig.FolderPath =
            _settings.ScheduleConfig.FolderPaths.FirstOrDefault() ?? string.Empty;

        if (_settings.ScheduleConfig.FolderPaths.Count == 0)
        {
            IsSchedulerEnabled = false;
        }

        await SaveAutomationSettingsAsync();
        SchedulerStatusMessage = $"Removed '{Path.GetFileName(folderPath)}' from Automation.";
    }

    private async Task SaveDesktopIntegrationAsync()
    {
        _settings.StartWithWindows = StartWithWindows;
        _settings.StartMinimizedToTray = StartMinimizedToTray;
        _settings.MinimizeToTrayOnClose = MinimizeToTrayOnClose;
        _settings.ShowTrayNotifications = ShowTrayNotifications;

        try
        {
            WindowsStartupService.SetEnabled(StartWithWindows, StartMinimizedToTray);
            await _settingsService.SaveAsync(_settings);
            DesktopIntegrationStatusMessage = StartWithWindows
                ? "Saved. File Organizer Pro will start with Windows and stay in the system tray."
                : "Saved. File Organizer Pro will not start automatically with Windows.";
        }
        catch (Exception ex)
        {
            DesktopIntegrationStatusMessage = ex.Message;
        }
    }

    private async Task RunSchedulerNowAsync()
    {
        if (AutomationFolders.Count == 0)
        {
            SchedulerStatusMessage = "Add at least one Automation folder first.";
            return;
        }

        if (SchedulerActionMode == ScheduleActionMode.RunSafeNonOverwritingProfile &&
            !_dialogService.Confirm(
                "Organize selected folders now?",
                "Files in the selected folder(s) will be moved into category folders now. Existing files will never be overwritten, and the run will be recorded for Undo. Continue?"))
        {
            return;
        }

        // "Organize Now" confirms this one run only. It must not silently
        // enable the periodic schedule as a side effect.
        var previouslyEnabled = _settings.ScheduleConfig.IsEnabled;
        SyncSchedulerConfigFromEditor();
        _settings.ScheduleConfig.IsEnabled = previouslyEnabled;
        _scheduleService.UpdateConfig(
            _settings.ScheduleConfig,
            _settings.CategoryRules,
            _settings.AdvancedRules,
            _settingsService.AppDataDirectory);

        IsAutomationRunning = true;
        try
        {
            var result = await _scheduleService.RunNowAsync();
            SchedulerStatusMessage = result.Summary;
            await _settingsService.SaveAsync(_settings);
            await RefreshJournalAndUndoStateAsync();
        }
        catch (Exception ex)
        {
            SchedulerStatusMessage = ex.Message;
        }
        finally
        {
            IsAutomationRunning = false;
            NotifySchedulerStateChanged();
        }
    }

    private void OnAutomationRunCompleted(object? sender, ScheduleRunResult result)
    {
        void Apply()
        {
            IsAutomationRunning = false;
            SchedulerStatusMessage = result.Summary;
            NotifySchedulerStateChanged();
            _ = RefreshJournalAndUndoStateAsync();

            if (ShowTrayNotifications && _settings.ScheduleConfig.NotifyOnCompletion &&
                (result.OrganizedCount > 0 || result.FailedCount > 0))
            {
                TrayNotificationRequested?.Invoke(this, result.Summary);
            }
        }

        if (_uiContext is not null && SynchronizationContext.Current != _uiContext)
        {
            _uiContext.Post(_ => Apply(), null);
        }
        else
        {
            Apply();
        }
    }

    // V2: File Utilities

    private bool EnsureUtilityFolderSelected()
    {
        if (!string.IsNullOrWhiteSpace(SelectedFolderPath) && Directory.Exists(SelectedFolderPath))
        {
            return true;
        }

        UtilityStatusMessage = "Choose a folder first, then run a Power Tool on it.";
        return false;
    }

    private async Task ScanLargeFilesAsync()
    {
        if (!EnsureUtilityFolderSelected())
        {
            return;
        }

        IsUtilityBusy = true;
        UtilityStatusMessage = null;
        try
        {
            var result = await _fileUtilitiesService.FindLargeFilesAsync(
                SelectedFolderPath,
                minSizeBytes: (long)LargeFileThresholdMb * 1024L * 1024L,
                includeSubfolders: IncludeSubfolders);
            LargeFiles = result.Files;
            UtilityStatusMessage = result.Count == 0
                ? $"No files larger than {LargeFileThresholdMb} MB were found."
                : $"Found {result.Count} large file(s) totaling {result.FormattedTotalSize}. Nothing was deleted.";
        }
        catch (Exception ex)
        {
            UtilityStatusMessage = ex.Message;
        }
        finally
        {
            IsUtilityBusy = false;
        }
    }

    private async Task ScanDuplicatesAsync()
    {
        if (!EnsureUtilityFolderSelected())
        {
            return;
        }

        IsUtilityBusy = true;
        UtilityStatusMessage = null;
        try
        {
            var result = await _fileUtilitiesService.FindDuplicatesAsync(
                SelectedFolderPath,
                includeSubfolders: IncludeSubfolders);
            DuplicateFiles = result.Groups
                .SelectMany(g => g.Files)
                .OrderBy(f => f.GroupId)
                .ThenByDescending(f => f.IsPrimaryKeepRecommended)
                .ThenBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase)
                .ToList();
            UtilityStatusMessage = result.Groups.Count == 0
                ? "No exact duplicates were found."
                : $"Found {result.Groups.Count} duplicate group(s), {result.TotalDuplicateFiles} file(s), {result.FormattedReclaimableSize} potentially reclaimable. Nothing was deleted.";
        }
        catch (Exception ex)
        {
            UtilityStatusMessage = ex.Message;
        }
        finally
        {
            IsUtilityBusy = false;
        }
    }

    private async Task CleanEmptyFoldersAsync()
    {
        if (!EnsureUtilityFolderSelected())
        {
            return;
        }

        if (!_dialogService.Confirm(
                "Clean empty folders?",
                "Only genuinely empty folders will be removed, preferably through the Windows Recycle Bin. Files are never removed by this tool. Continue?",
                isDestructiveWarning: true))
        {
            return;
        }

        IsUtilityBusy = true;
        UtilityStatusMessage = null;
        try
        {
            var result = await Task.Run(() => _fileUtilitiesService.CleanEmptyFolders(
                SelectedFolderPath,
                includeSubfolders: true,
                sendToRecycleBin: true,
                protectedFolders: [_settingsService.AppDataDirectory]));
            EmptyFolderOutcomes = result.Outcomes;
            UtilityStatusMessage = result.SummaryMessage;
            await RefreshJournalAndUndoStateAsync();
        }
        catch (Exception ex)
        {
            UtilityStatusMessage = ex.Message;
        }
        finally
        {
            IsUtilityBusy = false;
        }
    }

    private async Task ComputeIntegrityAsync()
    {
        if (!EnsureUtilityFolderSelected())
        {
            return;
        }

        IsUtilityBusy = true;
        UtilityStatusMessage = null;
        try
        {
            IntegrityItems = await _fileUtilitiesService.ComputeIntegrityHashesAsync(
                SelectedFolderPath,
                includeSubfolders: IncludeSubfolders);
            UtilityStatusMessage = $"Computed SHA-256 hashes for {IntegrityItems.Count} file(s).";
            await RefreshJournalAndUndoStateAsync();
        }
        catch (Exception ex)
        {
            UtilityStatusMessage = ex.Message;
        }
        finally
        {
            IsUtilityBusy = false;
        }
    }

    private void PreviewBulkRename()
    {
        UtilityStatusMessage = null;
        if (!EnsureUtilityFolderSelected())
        {
            return;
        }

        try
        {
            var extension = BulkRenameExtensionFilter.Trim();
            if (extension.Length > 0 && !extension.StartsWith('.'))
            {
                extension = "." + extension;
            }

            BulkRenamePlan = _bulkRenameService.BuildPreviewPlan(new BulkRenameOptions
            {
                FolderPath = SelectedFolderPath,
                Prefix = BulkRenamePrefix,
                Suffix = BulkRenameSuffix,
                FindText = BulkRenameFindText,
                ReplaceText = BulkRenameReplaceText,
                CaseMode = BulkRenameCaseMode,
                NumberingMode = BulkRenameNumberingMode,
                StartNumber = 1,
                ExtensionFilter = string.IsNullOrWhiteSpace(extension) ? null : extension,
                IncludeSubfolders = IncludeSubfolders,
                ProtectedAppDataPath = _settingsService.AppDataDirectory
            });
            UtilityStatusMessage = BulkRenameSummary;
        }
        catch (Exception ex)
        {
            BulkRenamePlan = null;
            UtilityStatusMessage = ex.Message;
        }
    }

    private async Task ExecuteBulkRenameAsync()
    {
        if (BulkRenamePlan is null || !BulkRenamePlan.CanExecute)
        {
            UtilityStatusMessage = "Build a valid bulk-rename preview first.";
            return;
        }

        if (!_dialogService.Confirm(
                "Rename files?",
                $"{BulkRenamePlan.RenameCount} file(s) will be renamed. The operation is recorded in the journal so it can be undone. Continue?"))
        {
            return;
        }

        IsUtilityBusy = true;
        try
        {
            var count = BulkRenamePlan.RenameCount;
            await _bulkRenameService.ExecuteRenameAsync(BulkRenamePlan);
            BulkRenamePlan = null;
            UtilityStatusMessage = $"Renamed {count} file(s). Use Undo Rename if you change your mind.";
            await RefreshJournalAndUndoStateAsync();
        }
        catch (Exception ex)
        {
            UtilityStatusMessage = ex.Message;
        }
        finally
        {
            IsUtilityBusy = false;
        }
    }

    private async Task UndoBulkRenameAsync()
    {
        IsUtilityBusy = true;
        try
        {
            await _bulkRenameService.UndoLastRenameAsync();
            UtilityStatusMessage = "Bulk rename undone. Original file names were restored where safely possible.";
            await RefreshJournalAndUndoStateAsync();
        }
        catch (Exception ex)
        {
            UtilityStatusMessage = ex.Message;
        }
        finally
        {
            IsUtilityBusy = false;
        }
    }

    private void OpenUtilityItemFolder(object? parameter)
    {
        var path = parameter as string;
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var folder = Directory.Exists(path)
            ? path
            : Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder))
        {
            _dialogService.OpenFolderInExplorer(folder);
        }
    }

}
