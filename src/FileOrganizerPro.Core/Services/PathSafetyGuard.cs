namespace FileOrganizerPro.Core.Services;

public sealed record FolderValidationResult(bool IsValid, string? NormalizedPath, string? ErrorMessage, string? RecoveryGuidance)
{
    public static FolderValidationResult Ok(string normalizedPath) =>
        new(true, normalizedPath, null, null);

    public static FolderValidationResult Fail(string error, string guidance) =>
        new(false, null, error, guidance);
}

public static class PathSafetyGuard
{
    public static StringComparison PathComparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public static StringComparer PathComparer =>
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private static readonly HashSet<string> ProtectedInternalFileNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "journal.json",
        "journal.json.tmp",
        "settings.json",
        "settings.json.tmp",
        ".fileorganizerpro-journal.json",
        ".fileorganizerpro.log"
    };

    public static string GetDefaultAppDataDirectory()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
        {
            localAppData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".file-organizer-pro");
        }

        return NormalizeDirectoryPath(Path.Combine(localAppData, "FileOrganizerPro"));
    }

    public static string NormalizeDirectoryPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path.Trim());
        var root = Path.GetPathRoot(fullPath);

        if (!string.IsNullOrEmpty(root) && string.Equals(fullPath, root, PathComparison))
        {
            return fullPath;
        }

        return fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    public static string NormalizeFilePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Path.GetFullPath(path.Trim());
    }

    public static FolderValidationResult ValidateSourceFolder(string? folderPath, string? protectedAppDataPath = null)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            return FolderValidationResult.Fail(
                "Please choose a folder to organize.",
                "Select a folder such as Downloads or a project folder using the Choose Folder button.");
        }

        string normalized;
        try
        {
            normalized = NormalizeDirectoryPath(folderPath);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return FolderValidationResult.Fail(
                "The selected folder path is not valid.",
                "Check that the folder path does not contain invalid characters or exceed Windows path limits.");
        }

        var root = Path.GetPathRoot(normalized);
        if (!string.IsNullOrEmpty(root) && string.Equals(normalized, root, PathComparison))
        {
            return FolderValidationResult.Fail(
                "Organizing an entire drive root (such as C:\\) is blocked for safety.",
                "Choose a specific user folder instead, such as Downloads, Desktop, or Pictures.");
        }

        if (IsCriticalSystemDirectory(normalized))
        {
            return FolderValidationResult.Fail(
                "Organizing a protected system folder is blocked to keep Windows working properly.",
                "Choose a personal folder such as Downloads, Documents, or a subfolder inside your user profile.");
        }

        var appBaseDir = TryNormalizeDirectory(AppContext.BaseDirectory);
        if (appBaseDir is not null &&
            (string.Equals(normalized, appBaseDir, PathComparison) || IsStrictlyWithinScope(appBaseDir, normalized)))
        {
            return FolderValidationResult.Fail(
                "Organizing the File Organizer Pro application folder is blocked.",
                "Choose one of your personal folders instead of the folder where this app is installed.");
        }

        var appDataDir = TryNormalizeDirectory(protectedAppDataPath ?? GetDefaultAppDataDirectory());
        if (appDataDir is not null &&
            (string.Equals(normalized, appDataDir, PathComparison) || IsStrictlyWithinScope(appDataDir, normalized)))
        {
            return FolderValidationResult.Fail(
                "Organizing File Organizer Pro's own settings and journal folder is blocked.",
                "Choose a personal folder outside the app's internal data directory.");
        }

        DirectoryInfo dirInfo;
        try
        {
            dirInfo = new DirectoryInfo(normalized);
            if (!dirInfo.Exists)
            {
                return FolderValidationResult.Fail(
                    "The selected folder could not be found.",
                    "Make sure the folder still exists and any external drive is connected, then try again.");
            }

            if (IsSymbolicLinkOrJunction(dirInfo))
            {
                return FolderValidationResult.Fail(
                    "The selected folder is a symbolic link or shortcut folder.",
                    "Select the real target folder directly so files stay strictly within your chosen folder.");
            }
        }
        catch (UnauthorizedAccessException)
        {
            return FolderValidationResult.Fail(
                "Windows denied access to the selected folder.",
                "Choose a folder inside your user account or check the folder's security permissions.");
        }
        catch (IOException)
        {
            return FolderValidationResult.Fail(
                "The selected folder cannot be read right now.",
                "Verify that the drive is connected and accessible, then try scanning again.");
        }

        return FolderValidationResult.Ok(normalized);
    }

    public static bool IsStrictlyWithinScope(string normalizedScopeRoot, string candidatePath)
    {
        if (string.IsNullOrWhiteSpace(normalizedScopeRoot) || string.IsNullOrWhiteSpace(candidatePath))
        {
            return false;
        }

        string normalizedCandidate;
        try
        {
            normalizedCandidate = Path.GetFullPath(candidatePath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return false;
        }

        var rootClean = normalizedScopeRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.Equals(normalizedCandidate, rootClean, PathComparison))
        {
            return false;
        }

        var requiredPrefix = rootClean + Path.DirectorySeparatorChar;
        return normalizedCandidate.StartsWith(requiredPrefix, PathComparison);
    }

    public static bool IsSymbolicLinkOrJunction(FileSystemInfo info)
    {
        try
        {
            if (info.LinkTarget is not null)
            {
                return true;
            }
        }
        catch (IOException)
        {
            return (info.Attributes & FileAttributes.ReparsePoint) != 0;
        }
        catch (UnauthorizedAccessException)
        {
            return (info.Attributes & FileAttributes.ReparsePoint) != 0;
        }

        return false;
    }

    public static bool IsProtectedAppPath(string candidateFullPath, string? protectedAppDataPath)
    {
        var appDataDir = TryNormalizeDirectory(protectedAppDataPath ?? GetDefaultAppDataDirectory());
        if (appDataDir is not null)
        {
            if (string.Equals(candidateFullPath, appDataDir, PathComparison) ||
                IsStrictlyWithinScope(appDataDir, candidateFullPath))
            {
                return true;
            }
        }

        var fileName = Path.GetFileName(candidateFullPath);
        if (fileName.StartsWith(".fileorganizerpro", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (appDataDir is not null && ProtectedInternalFileNames.Contains(fileName))
        {
            var parent = Path.GetDirectoryName(candidateFullPath);
            if (parent is not null && string.Equals(TryNormalizeDirectory(parent), appDataDir, PathComparison))
            {
                return true;
            }
        }

        return false;
    }

    public static string ResolveUniqueDestinationPath(
        string destinationDirectory,
        string fileName,
        ISet<string>? reservedDestinationPaths = null)
    {
        var baseName = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        if (string.IsNullOrEmpty(baseName))
        {
            baseName = fileName;
            extension = string.Empty;
        }

        for (var counter = 1; counter <= 10_000; counter++)
        {
            var candidateName = $"{baseName} ({counter}){extension}";
            var candidateFull = Path.Combine(destinationDirectory, candidateName);

            var reserved = reservedDestinationPaths is not null && reservedDestinationPaths.Contains(candidateFull);
            if (!reserved && !File.Exists(candidateFull) && !Directory.Exists(candidateFull))
            {
                return candidateFull;
            }
        }

        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        return Path.Combine(destinationDirectory, $"{baseName} ({uniqueSuffix}){extension}");
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 0)
        {
            return "0 B";
        }

        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        var unitIndex = 0;

        while (value >= 1024 && unitIndex < units.Length - 1)
        {
            value /= 1024;
            unitIndex++;
        }

        return unitIndex == 0
            ? $"{bytes} B"
            : $"{value:0.#} {units[unitIndex]}";
    }

    private static bool IsCriticalSystemDirectory(string normalizedPath)
    {
        Environment.SpecialFolder[] protectedFolders =
        [
            Environment.SpecialFolder.Windows,
            Environment.SpecialFolder.System,
            Environment.SpecialFolder.SystemX86,
            Environment.SpecialFolder.ProgramFiles,
            Environment.SpecialFolder.ProgramFilesX86,
            Environment.SpecialFolder.CommonApplicationData
        ];

        foreach (var special in protectedFolders)
        {
            var path = TryNormalizeDirectory(Environment.GetFolderPath(special));
            if (string.IsNullOrEmpty(path))
            {
                continue;
            }

            if (string.Equals(normalizedPath, path, PathComparison) ||
                IsStrictlyWithinScope(path, normalizedPath))
            {
                return true;
            }
        }

        return false;
    }

    private static string? TryNormalizeDirectory(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        try
        {
            return NormalizeDirectoryPath(path);
        }
        catch
        {
            return null;
        }
    }
}
