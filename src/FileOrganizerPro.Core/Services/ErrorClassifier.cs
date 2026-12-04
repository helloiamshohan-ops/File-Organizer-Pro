namespace FileOrganizerPro.Core.Services;

public sealed record ClassifiedError(
    string Code,
    string FriendlyMessage,
    string RecoveryGuidance);

public static class ErrorClassifier
{
    private const int HResultSharingViolation = unchecked((int)0x80070020);
    private const int HResultLockViolation = unchecked((int)0x80070021);
    private const int HResultDiskFull = unchecked((int)0x80070070);
    private const int HResultHandleDiskFull = unchecked((int)0x80070027);

    public static ClassifiedError Classify(Exception exception)
    {
        return exception switch
        {
            UnauthorizedAccessException => new ClassifiedError(
                "ACCESS_DENIED",
                "Permission was denied when accessing this item.",
                "Check if the file is marked Read-Only, owned by another Windows account, or protected by Controlled Folder Access."),

            PathTooLongException => new ClassifiedError(
                "PATH_TOO_LONG",
                "The file path is longer than Windows allows for this folder.",
                "Shorten the destination folder name or move the folder closer to your user profile, then preview again."),

            FileNotFoundException => new ClassifiedError(
                "FILE_MISSING",
                "The file could not be found because it was moved, renamed, or deleted outside the app.",
                "Run a fresh Preview to see the current contents of the folder."),

            DirectoryNotFoundException => new ClassifiedError(
                "FOLDER_MISSING",
                "A required folder could not be found or an external drive was disconnected.",
                "Confirm the folder and drive are still available, then run Preview again."),

            IOException ioEx when IsDiskFull(ioEx) => new ClassifiedError(
                "DISK_FULL",
                "There is not enough free space on the drive to finish this operation.",
                "Free up space on the drive (or use Move instead of Copy on the same drive) and run Preview again for remaining files."),

            IOException ioEx when IsFileLocked(ioEx) => new ClassifiedError(
                "FILE_LOCKED",
                "This file is currently open or locked by another program.",
                "Close any program using this file (such as Office, a PDF viewer, media player, or cloud sync) and run again."),

            IOException => new ClassifiedError(
                "IO_ERROR",
                "Windows reported a storage or file conflict while processing this item.",
                "Make sure the file is not open in another app and the drive is healthy, then preview the folder again."),

            _ => new ClassifiedError(
                "UNEXPECTED_ERROR",
                "This item could not be processed safely.",
                "Check that you can open the file normally in File Explorer, then run Preview again.")
        };
    }

    public static bool IsFileLocked(IOException exception)
    {
        return exception.HResult is HResultSharingViolation or HResultLockViolation ||
               exception.Message.Contains("being used by another process", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsDiskFull(IOException exception)
    {
        return exception.HResult is HResultDiskFull or HResultHandleDiskFull ||
               exception.Message.Contains("not enough space on the disk", StringComparison.OrdinalIgnoreCase) ||
               exception.Message.Contains("No space left on device", StringComparison.OrdinalIgnoreCase);
    }
}
