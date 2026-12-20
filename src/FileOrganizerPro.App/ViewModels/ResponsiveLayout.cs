namespace FileOrganizerPro.App.ViewModels;

/// <summary>
/// Width breakpoints used by the WPF shell. Keeping the decision logic in a
/// small pure type makes the responsive behaviour testable without needing to
/// render a window, while MainWindow applies the resulting dimensions.
/// </summary>
public enum WindowLayoutMode
{
    Compact,
    Standard,
    Wide,
    Ultrawide
}

public sealed record ResponsiveLayoutSettings(
    WindowLayoutMode Mode,
    double SidebarWidth,
    double PagePadding,
    bool IsSidebarCompact,
    bool ShowHomeInsightRail,
    int QuickFolderColumns,
    int AutomationColumns,
    double FilterSearchWidth)
{
    public static ResponsiveLayoutSettings FromWindowWidth(double width)
    {
        if (double.IsNaN(width) || width <= 0)
        {
            width = 1180;
        }

        return width switch
        {
            < 1040 => new ResponsiveLayoutSettings(
                WindowLayoutMode.Compact,
                SidebarWidth: 78,
                PagePadding: 20,
                IsSidebarCompact: true,
                ShowHomeInsightRail: false,
                QuickFolderColumns: 2,
                AutomationColumns: 1,
                FilterSearchWidth: 200),
            < 1500 => new ResponsiveLayoutSettings(
                WindowLayoutMode.Standard,
                SidebarWidth: 232,
                PagePadding: 28,
                IsSidebarCompact: false,
                ShowHomeInsightRail: false,
                QuickFolderColumns: 4,
                AutomationColumns: width >= 1250 ? 2 : 1,
                FilterSearchWidth: width >= 1300 ? 280 : 220),
            < 2100 => new ResponsiveLayoutSettings(
                WindowLayoutMode.Wide,
                SidebarWidth: 256,
                PagePadding: 36,
                IsSidebarCompact: false,
                ShowHomeInsightRail: true,
                QuickFolderColumns: 4,
                AutomationColumns: 2,
                FilterSearchWidth: 340),
            _ => new ResponsiveLayoutSettings(
                WindowLayoutMode.Ultrawide,
                SidebarWidth: 280,
                PagePadding: 44,
                IsSidebarCompact: false,
                ShowHomeInsightRail: true,
                QuickFolderColumns: 4,
                AutomationColumns: 2,
                FilterSearchWidth: 420)
        };
    }
}
