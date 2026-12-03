namespace FileOrganizerPro.App.Services;

public interface IDialogService
{
    string? PickFolder(string? initialDirectory = null);

    string? PickSaveCsvPath(string suggestedFileName);

    bool Confirm(string title, string message, bool isDestructiveWarning = false);

    void OpenFolderInExplorer(string folderPath);
}
