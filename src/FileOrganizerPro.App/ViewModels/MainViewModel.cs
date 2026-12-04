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
    private readonly WindowsRecycleBinService _recycleBinService;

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
    private string? _schedulerStatusMessage;

    // V2: File Utilities
    private bool _isUtilitiesViewVisible;
    private string? _utilityStatusMessage;
    private string _utilityBulkRenameFolder = string.Empty;
    private string _bulkRenamePrefix = string.Empty;
    private string _bulkRenameSuffix = string.Empty;
    private string _bulkRenameFindText = string.Empty;
    private string _bulkRenameReplaceText = string.Empty;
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
        var appDataDir = settingsService?.AppDataDirectory ?? PathSafetyGuard.GetDefaultAppDataDirectory();
        _settingsService = settingsService ?? new SettingsService(appDataDir);
        _journalService = journalService ?? new OperationJournalService(appDataDir);
        _logger = logger ?? new LocalDiagnosticLogger(appDataDir);
        _dialogService = dialogService ?? new WpfDialogService();
        _profileService = new ProfileService();
        _recycleBinService = new WindowsRecycleBinService();
        _fileUtilitiesService = new FileUtilitiesService(_recycleBinService, _journalService);

        _planner = new OrganizationPlanner();
        _executor = new OrganizationExecutor(_journalService, _logger);
        _undoService = new UndoService(_journalService, _logger);
        _batchService = new BatchOrganizationService(_executor, _planner);
        _watchService = new FolderWatchService();
        _scheduleService = new InAppScheduleService(
            _watchService, _planner, _executor, _journalService,
            _settings.ScheduleConfig);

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
        TogglePinProfileCommand = new RelayCommand(param => TogglePinProfile(param as string));

        // V2: Batch commands
        GenerateBatchPreviewCommand = new AsyncRelayCommand(GenerateBatchPreviewAsync);
        ExecuteBatchCommand = new AsyncRelayCommand(ExecuteBatchAsync);

        // V2: Watch commands
        StartWatchingCommand = new AsyncRelayCommand(param => StartWatchingAsync(param as string));
        StopWatchingCommand = new RelayCommand(param => StopWatching(param as string));
        PauseWatchingCommand = new RelayCommand(() => _watchService.Pause());
        ResumeWatchingCommand = new RelayCommand(() => _watchService.Resume());
        ClearWatchQueueCommand = new RelayCommand(() => _watchService.ClearQueue());
        RefreshWatchStatusCommand = new RelayCommand(() => OnPropertyChanged(nameof(WatchStatus)));

        // V2: Scheduler commands
        ToggleSchedulerCommand = new RelayCommand(ToggleScheduler);
        ApplySchedulerSettingsCommand = new RelayCommand(ApplySchedulerSettings);
        RunSchedulerNowCommand = new AsyncRelayCommand(RunSchedulerNowAsync);

        // V2: File Utilities commands
        ScanLargeFilesCommand = new AsyncRelayCommand(ScanLargeFilesAsync);
        ScanDuplicatesCommand = new AsyncRelayCommand(ScanDuplicatesAsync);
        CleanEmptyFoldersCommand = new AsyncRelayCommand(CleanEmptyFoldersAsync);
        ComputeIntegrityCommand = new AsyncRelayCommand(ComputeIntegrityAsync);
    }

    public ObservableCollection<string> RecentFolders { get; } = [];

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
    public RelayCommand TogglePinProfileCommand { get; }

    // V2: Batch commands
    public AsyncRelayCommand GenerateBatchPreviewCommand { get; }
    public AsyncRelayCommand ExecuteBatchCommand { get; }

    // V2: Watch commands
    public AsyncRelayCommand StartWatchingCommand { get; }
    public RelayCommand StopWatchingCommand { get; }
    public RelayCommand PauseWatchingCommand { get; }
    public RelayCommand ResumeWatchingCommand { get; }
    public RelayCommand ClearWatchQueueCommand { get; }
    public RelayCommand RefreshWatchStatusCommand { get; }

    // V2: Scheduler commands
    public RelayCommand ToggleSchedulerCommand { get; }
    public RelayCommand ApplySchedulerSettingsCommand { get; }
    public AsyncRelayCommand RunSchedulerNowCommand { get; }

    // V2: File Utilities commands
    public AsyncRelayCommand ScanLargeFilesCommand { get; }
    public AsyncRelayCommand ScanDuplicatesCommand { get; }
    public AsyncRelayCommand CleanEmptyFoldersCommand { get; }
    public AsyncRelayCommand ComputeIntegrityCommand { get; }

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
            }
        }
    }

    public int SchedulerIntervalMinutes
    {
        get => _schedulerIntervalMinutes;
        set
        {
            if (SetProperty(ref _schedulerIntervalMinutes, value))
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
            if (SetProperty(ref _schedulerQuietStartHour, value))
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
            if (SetProperty(ref _schedulerQuietEndHour, value))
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
        private set => SetProperty(ref _isUtilityBusy, value);
    }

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
            FolderStatusError = "Multiple items were dropped.";
            FolderStatusGuidance = "Drop a single folder to preview and organize its files.";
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
        if (IsExecuting || IsScanning || CurrentPlan is null || IsPreviewOutdated || CurrentPlan.ActionableCount == 0)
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
        OnPropertyChanged(nameof(Profiles));
        OnPropertyChanged(nameof(PinnedProfiles));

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
                OnPropertyChanged(nameof(Profiles));
                OnPropertyChanged(nameof(PinnedProfiles));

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
        OnPropertyChanged(nameof(Profiles));
        OnPropertyChanged(nameof(PinnedProfiles));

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

    private void TogglePinProfile(string? profileId)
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
        OnPropertyChanged(nameof(Profiles));
        OnPropertyChanged(nameof(PinnedProfiles));
    }

    // V2: Batch

    private async Task GenerateBatchPreviewAsync()
    {
        BatchStatusMessage = null;

        var selectedFolders = _settings.RecentFolders.Where(Directory.Exists).ToList();
        if (selectedFolders.Count == 0)
        {
            BatchStatusMessage = "No recent folders available. Organize a folder first to add it to recent folders.";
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

        var profile = _settings.Profiles.FirstOrDefault(p => p.AutoOrganizeInWatchMode)
            ?? _settings.Profiles.FirstOrDefault();

        if (profile is null)
        {
            WatchStatusMessage = "No organization profile available for watch folder.";
            return;
        }

        var config = new WatchFolderConfig
        {
            FolderPath = folderPath,
            ProfileId = profile.Id,
            ProfileName = profile.Name,
            IsActive = true,
            AutoOrganizeOptIn = profile.AutoOrganizeInWatchMode
        };

        try
        {
            _watchService.StartWatch(config);
            _settings.WatchConfigs.Add(config);
            await _settingsService.SaveAsync(_settings);
            WatchStatusMessage = $"Watching '{Path.GetFileName(folderPath)}'. New files go to the review queue by default.";
            OnPropertyChanged(nameof(WatchStatus));
            OnPropertyChanged(nameof(WatchQueue));
        }
        catch (Exception ex)
        {
            WatchStatusMessage = ex.Message;
        }
    }

    private void StopWatching(string? folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            return;
        }

        _watchService.StopWatch(folderPath);
        _settings.WatchConfigs.RemoveAll(c => string.Equals(c.FolderPath, folderPath, StringComparison.OrdinalIgnoreCase));
        OnPropertyChanged(nameof(WatchStatus));
        OnPropertyChanged(nameof(WatchQueue));
    }

    private void ToggleScheduler()
    {
        _settings.ScheduleConfig.IsEnabled = !_settings.ScheduleConfig.IsEnabled;
        _scheduleService.UpdateConfig(_settings.ScheduleConfig);
        IsSchedulerEnabled = _settings.ScheduleConfig.IsEnabled;
        SchedulerStatusMessage = _settings.ScheduleConfig.IsEnabled
            ? "Scheduler enabled. In-app scheduled checks will run per your interval."
            : "Scheduler disabled.";
        OnPropertyChanged(nameof(ScheduleStatus));
    }

    private void ApplySchedulerSettings()
    {
        _settings.ScheduleConfig.IntervalMinutes = SchedulerIntervalMinutes;
        _settings.ScheduleConfig.UseQuietHours = SchedulerUseQuietHours;
        _settings.ScheduleConfig.QuietHoursStartHour = SchedulerQuietStartHour;
        _settings.ScheduleConfig.QuietHoursEndHour = SchedulerQuietEndHour;
        _scheduleService.UpdateConfig(_settings.ScheduleConfig);
        OnPropertyChanged(nameof(ScheduleStatus));
        SchedulerStatusMessage = "Scheduler settings applied.";
    }

    private async Task RunSchedulerNowAsync()
    {
        await _scheduleService.ExecuteScheduledCheckAsync();
        SchedulerStatusMessage = "Scheduled check completed. Review the Activity timeline for results.";
        OnPropertyChanged(nameof(ScheduleStatus));
    }

    // V2: File Utilities

    private async Task ScanLargeFilesAsync()
    {
        IsUtilityBusy = true;
        UtilityStatusMessage = null;

        try
        {
            if (string.IsNullOrWhiteSpace(SelectedFolderPath) || !Directory.Exists(SelectedFolderPath))
            {
                UtilityStatusMessage = "Select a folder first.";
                return;
            }

            var result = await _fileUtilitiesService.FindLargeFilesAsync(
                SelectedFolderPath,
                minSizeBytes: 10_000_000,
                includeSubfolders: IncludeSubfolders);

            UtilityStatusMessage = $"Found {result.Count} large file(s) totaling {result.FormattedTotalSize}.";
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
        IsUtilityBusy = true;
        UtilityStatusMessage = null;

        try
        {
            if (string.IsNullOrWhiteSpace(SelectedFolderPath) || !Directory.Exists(SelectedFolderPath))
            {
                UtilityStatusMessage = "Select a folder first.";
                return;
            }

            var result = await _fileUtilitiesService.FindDuplicatesAsync(
                SelectedFolderPath,
                includeSubfolders: IncludeSubfolders);

            UtilityStatusMessage = $"Found {result.Groups.Count} duplicate group(s), {result.TotalDuplicateFiles} file(s), {result.FormattedReclaimableSize} reclaimable.";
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
        IsUtilityBusy = true;
        UtilityStatusMessage = null;

        try
        {
            if (string.IsNullOrWhiteSpace(SelectedFolderPath) || !Directory.Exists(SelectedFolderPath))
            {
                UtilityStatusMessage = "Select a folder first.";
                return;
            }

            if (!_dialogService.Confirm("Confirm Empty Folder Cleanup",
                "This will list and remove empty folders. Folders are sent to the Windows Recycle Bin when available. Continue?"))
            {
                return;
            }

            var result = _fileUtilitiesService.CleanEmptyFolders(
                SelectedFolderPath,
                includeSubfolders: IncludeSubfolders,
                sendToRecycleBin: true);

            UtilityStatusMessage = result.SummaryMessage;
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
        IsUtilityBusy = true;
        UtilityStatusMessage = null;

        try
        {
            if (string.IsNullOrWhiteSpace(SelectedFolderPath) || !Directory.Exists(SelectedFolderPath))
            {
                UtilityStatusMessage = "Select a folder first.";
                return;
            }

            var result = await _fileUtilitiesService.ComputeIntegrityHashesAsync(
                SelectedFolderPath,
                includeSubfolders: IncludeSubfolders);

            UtilityStatusMessage = $"Computed SHA-256 hashes for {result.Count} file(s).";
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
}
