using System.Diagnostics;
using System.IO;
using System.Windows;
using FileOrganizerPro.Core.Services;
using Microsoft.Win32;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;

namespace FileOrganizerPro.App.Services;

public sealed class WpfDialogService : IDialogService
{
    public string? PickOpenFile(string? filter = null)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select a File Organizer Pro profile file",
            Filter = string.IsNullOrWhiteSpace(filter)
                ? "Profile files (*.fopprofile.json)|*.fopprofile.json|All files (*.*)|*.*"
                : filter,
            Multiselect = false
        };

        var owner = Application.Current?.MainWindow;
        var accepted = owner is not null && owner.IsLoaded
            ? dialog.ShowDialog(owner)
            : dialog.ShowDialog();

        return accepted == true ? dialog.FileName : null;
    }

    public string? PickFolder(string? initialDirectory = null)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Choose a folder to preview and organize",
            Multiselect = false
        };

        if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        var owner = Application.Current?.MainWindow;
        var accepted = owner is not null && owner.IsLoaded
            ? dialog.ShowDialog(owner)
            : dialog.ShowDialog();

        return accepted == true ? dialog.FolderName : null;
    }

    public string? PickSaveCsvPath(string suggestedFileName)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export Operation Report (CSV)",
            Filter = "CSV Report (*.csv)|*.csv",
            DefaultExt = ".csv",
            AddExtension = true,
            FileName = suggestedFileName
        };

        var owner = Application.Current?.MainWindow;
        var accepted = owner is not null && owner.IsLoaded
            ? dialog.ShowDialog(owner)
            : dialog.ShowDialog();

        return accepted == true ? dialog.FileName : null;
    }

    public bool Confirm(string title, string message, bool isDestructiveWarning = false)
    {
        var owner = Application.Current?.MainWindow;
        var icon = isDestructiveWarning ? MessageBoxImage.Warning : MessageBoxImage.Question;
        var result = owner is not null && owner.IsLoaded
            ? MessageBox.Show(owner, message, title, MessageBoxButton.YesNo, icon, MessageBoxResult.No)
            : MessageBox.Show(message, title, MessageBoxButton.YesNo, icon, MessageBoxResult.No);

        return result == MessageBoxResult.Yes;
    }

    public void OpenFolderInExplorer(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            return;
        }

        try
        {
            var normalized = PathSafetyGuard.NormalizeDirectoryPath(folderPath);
            if (!Directory.Exists(normalized))
            {
                return;
            }

            var startInfo = new ProcessStartInfo("explorer.exe")
            {
                UseShellExecute = false
            };
            startInfo.ArgumentList.Add(normalized);
            Process.Start(startInfo);
        }
        catch
        {
            // Ignore explorer launch errors silently.
        }
    }
}
