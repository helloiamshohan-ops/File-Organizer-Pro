using System.IO;
using Microsoft.Win32;

namespace FileOrganizerPro.App.Services;

/// <summary>
/// Per-user Windows startup registration. HKCU Run requires no administrator
/// rights and is removed cleanly when the user turns the option off.
/// </summary>
public static class WindowsStartupService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "FileOrganizerPro";

    public static string BuildCommand(string executablePath, bool startMinimizedToTray)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        var command = $"\"{executablePath}\"";
        return startMinimizedToTray ? $"{command} --minimized" : command;
    }

    public static bool IsEnabled()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
        return key?.GetValue(ValueName) is string value &&
               !string.IsNullOrWhiteSpace(value);
    }

    public static void SetEnabled(bool enabled, bool startMinimizedToTray)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true)
            ?? throw new InvalidOperationException("Could not open the Windows startup registry key.");

        if (!enabled)
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
            return;
        }

        var executablePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
        {
            throw new InvalidOperationException(
                "Could not determine the File Organizer Pro executable path for Windows startup.");
        }

        key.SetValue(
            ValueName,
            BuildCommand(executablePath, startMinimizedToTray),
            RegistryValueKind.String);
    }
}
