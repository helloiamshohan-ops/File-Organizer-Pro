using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using FileOrganizerPro.App.Services;
using FileOrganizerPro.App.ViewModels;
using FileOrganizerPro.Core.Services;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;

namespace FileOrganizerPro.App;

public partial class App : Application
{
    private const string SingleInstanceMutexName = @"Local\FileOrganizerPro.SingleInstance";
    private const string ShowWindowEventName = @"Local\FileOrganizerPro.ShowWindow";

    private readonly LocalDiagnosticLogger _logger = new();
    private Mutex? _singleInstanceMutex;
    private EventWaitHandle? _showWindowEvent;
    private RegisteredWaitHandle? _showWindowWait;
    private TrayIconService? _trayIcon;
    private MainViewModel? _viewModel;
    private MainWindow? _mainWindow;
    private bool _exitRequested;
    private bool _trayHintShown;

    protected override async void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(
            initiallyOwned: true,
            SingleInstanceMutexName,
            out var createdNew);
        if (!createdNew)
        {
            try
            {
                using var existing = EventWaitHandle.OpenExisting(ShowWindowEventName);
                existing.Set();
            }
            catch
            {
                // The first instance may still be starting; exiting is safer
                // than running two automation engines at once.
            }

            Shutdown();
            return;
        }

        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        _showWindowEvent = new EventWaitHandle(
            initialState: false,
            EventResetMode.AutoReset,
            ShowWindowEventName);
        _showWindowWait = ThreadPool.RegisterWaitForSingleObject(
            _showWindowEvent,
            (_, _) => Dispatcher.BeginInvoke(ShowMainWindow),
            state: null,
            millisecondsTimeOutInterval: Timeout.Infinite,
            executeOnlyOnce: false);

        _viewModel = new MainViewModel(logger: _logger);
        _mainWindow = new MainWindow
        {
            DataContext = _viewModel
        };
        MainWindow = _mainWindow;
        _mainWindow.Closing += OnMainWindowClosing;
        _viewModel.TrayNotificationRequested += OnTrayNotificationRequested;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;

        await _viewModel.InitializeAsync();

        try
        {
            WindowsStartupService.SetEnabled(
                _viewModel.StartWithWindows,
                _viewModel.StartMinimizedToTray);
        }
        catch (Exception ex)
        {
            _logger.LogError($"Windows startup sync failed: {ex.GetType().Name}");
        }

        _trayIcon = new TrayIconService();
        _trayIcon.OpenRequested += (_, _) => ShowMainWindow();
        _trayIcon.OrganizeNowRequested += async (_, _) =>
        {
            ShowMainWindow();
            if (_viewModel.RunSchedulerNowCommand.CanExecute(null))
            {
                await _viewModel.RunSchedulerNowCommand.ExecuteAsync();
            }
        };
        _trayIcon.AutomationToggleRequested += async (_, _) =>
        {
            await _viewModel.SetAutomationEnabledAsync(!_viewModel.IsSchedulerEnabled);
            _trayIcon.SetAutomationEnabled(_viewModel.IsSchedulerEnabled);
        };
        _trayIcon.ExitRequested += (_, _) => ExitApplication();
        _trayIcon.SetAutomationEnabled(_viewModel.IsSchedulerEnabled);

        var startMinimized = e.Args.Any(arg =>
            string.Equals(arg, "--minimized", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(arg, "--tray", StringComparison.OrdinalIgnoreCase));

        if (startMinimized && _viewModel.StartMinimizedToTray)
        {
            _mainWindow.WindowState = WindowState.Minimized;
            _mainWindow.ShowInTaskbar = false;
            _mainWindow.Hide();
            if (_viewModel.ShowTrayNotifications)
            {
                _trayIcon.ShowNotification(
                    "File Organizer Pro is running",
                    _viewModel.IsSchedulerEnabled
                        ? "Automation is on. Double-click the tray icon to open the app."
                        : "Double-click the tray icon to open the app.");
            }
        }
        else
        {
            ShowMainWindow();
        }
    }

    private void OnMainWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_exitRequested || _viewModel is null || _mainWindow is null)
        {
            return;
        }

        if (!_viewModel.MinimizeToTrayOnClose)
        {
            _exitRequested = true;
            return;
        }

        e.Cancel = true;
        _mainWindow.Hide();
        _mainWindow.ShowInTaskbar = false;

        if (!_trayHintShown && _viewModel.ShowTrayNotifications)
        {
            _trayHintShown = true;
            _trayIcon?.ShowNotification(
                "Still running in the system tray",
                _viewModel.IsSchedulerEnabled
                    ? "Automation will keep organizing your selected folders. Right-click the tray icon to pause or exit."
                    : "Right-click the tray icon to open File Organizer Pro or exit.");
        }
    }

    private void ShowMainWindow()
    {
        if (_mainWindow is null)
        {
            return;
        }

        _mainWindow.ShowInTaskbar = true;
        _mainWindow.Show();
        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.WindowState = WindowState.Normal;
        }

        _mainWindow.Activate();
        _mainWindow.Focus();
    }

    private void ExitApplication()
    {
        _exitRequested = true;
        _trayIcon?.Dispose();
        _trayIcon = null;
        _mainWindow?.Close();
        Shutdown();
    }

    private void OnTrayNotificationRequested(object? sender, string message)
    {
        Dispatcher.BeginInvoke(() =>
            _trayIcon?.ShowNotification("File Organizer Pro", message));
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsSchedulerEnabled) &&
            _viewModel is not null)
        {
            Dispatcher.BeginInvoke(() =>
                _trayIcon?.SetAutomationEnabled(_viewModel.IsSchedulerEnabled));
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _showWindowWait?.Unregister(null);
        _showWindowEvent?.Dispose();
        _trayIcon?.Dispose();
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _logger.LogError($"Unhandled UI error: {e.Exception.GetType().Name}");
        MessageBox.Show(
            "An unexpected problem occurred in File Organizer Pro. Your files were not deleted.\n\nPlease refresh the folder preview and try again.",
            "File Organizer Pro",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        e.Handled = true;
    }
}
