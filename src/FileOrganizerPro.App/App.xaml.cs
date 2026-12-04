using System.Windows;
using System.Windows.Threading;
using FileOrganizerPro.App.ViewModels;
using FileOrganizerPro.Core.Services;

namespace FileOrganizerPro.App;

public partial class App : Application
{
    private readonly LocalDiagnosticLogger _logger = new();

    protected override async void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        base.OnStartup(e);

        var viewModel = new MainViewModel(logger: _logger);
        var mainWindow = new MainWindow
        {
            DataContext = viewModel
        };

        MainWindow = mainWindow;
        await viewModel.InitializeAsync();
        mainWindow.Show();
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
