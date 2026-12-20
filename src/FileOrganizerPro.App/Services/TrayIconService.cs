using System.Drawing;
using Forms = System.Windows.Forms;

namespace FileOrganizerPro.App.Services;

/// <summary>
/// Windows notification-area (system tray) integration. The tray icon stays
/// available while the main window is hidden so scheduled automation can keep
/// running without occupying the taskbar.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Forms.ToolStripMenuItem _automationItem;
    private Icon? _ownedIcon;
    private bool _disposed;

    public TrayIconService()
    {
        _automationItem = new Forms.ToolStripMenuItem("Pause automation");
        _automationItem.Click += (_, _) => AutomationToggleRequested?.Invoke(this, EventArgs.Empty);

        var openItem = new Forms.ToolStripMenuItem("Open File Organizer Pro");
        openItem.Click += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);

        var organizeNowItem = new Forms.ToolStripMenuItem("Organize selected folders now");
        organizeNowItem.Click += (_, _) => OrganizeNowRequested?.Invoke(this, EventArgs.Empty);

        var exitItem = new Forms.ToolStripMenuItem("Exit");
        exitItem.Click += (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty);

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(openItem);
        menu.Items.Add(organizeNowItem);
        menu.Items.Add(_automationItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(exitItem);

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = LoadApplicationIcon(),
            Text = "File Organizer Pro",
            ContextMenuStrip = menu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
        _notifyIcon.BalloonTipClicked += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? OpenRequested;
    public event EventHandler? OrganizeNowRequested;
    public event EventHandler? AutomationToggleRequested;
    public event EventHandler? ExitRequested;

    public void SetAutomationEnabled(bool enabled)
    {
        _automationItem.Text = enabled ? "Pause automation" : "Resume automation";
        _notifyIcon.Text = enabled
            ? "File Organizer Pro — automation on"
            : "File Organizer Pro — automation off";
    }

    public void ShowNotification(string title, string message)
    {
        if (_disposed || string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        _notifyIcon.ShowBalloonTip(
            timeout: 5000,
            tipTitle: title,
            tipText: message,
            tipIcon: Forms.ToolTipIcon.Info);
    }

    private Icon LoadApplicationIcon()
    {
        try
        {
            var processPath = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(processPath))
            {
                _ownedIcon = Icon.ExtractAssociatedIcon(processPath);
                if (_ownedIcon is not null)
                {
                    return _ownedIcon;
                }
            }
        }
        catch
        {
            // Fall through to the system application icon.
        }

        return SystemIcons.Application;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.Dispose();
        _ownedIcon?.Dispose();
    }
}
