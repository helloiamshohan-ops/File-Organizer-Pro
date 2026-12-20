using System.ComponentModel;
using System.IO.Packaging;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using FileOrganizerPro.App.Converters;
using FileOrganizerPro.App.ViewModels;
using Application = System.Windows.Application;
using Button = System.Windows.Controls.Button;
using DataFormats = System.Windows.DataFormats;
using DataGrid = System.Windows.Controls.DataGrid;
using DragDropEffects = System.Windows.DragDropEffects;
using DragEventArgs = System.Windows.DragEventArgs;
using RadioButton = System.Windows.Controls.RadioButton;
using Visibility = System.Windows.Visibility;
using Window = System.Windows.Window;

namespace FileOrganizerPro.App;

public partial class MainWindow : Window
{
    private readonly Dictionary<RadioButton, string> _navLabels = new();

    public MainWindow()
    {
        EnsureDesignResourcesLoaded();
        InitializeComponent();

        foreach (var button in new[]
                 {
                     HomeNavButton, PreviewNavButton, ReviewNavButton, ResultsNavButton,
                     UtilitiesNavButton, AutomationNavButton, SettingsNavButton, AboutNavButton
                 })
        {
            _navLabels[button] = button.Content?.ToString() ?? string.Empty;
        }

        Loaded += (_, _) => ApplyResponsiveLayout(ActualWidth);
        ApplyResponsiveLayout(Width);
    }

    private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e)
    {
        ApplyResponsiveLayout(e.NewSize.Width);
    }

    private void ApplyResponsiveLayout(double windowWidth)
    {
        if (!IsInitialized || windowWidth <= 0)
        {
            return;
        }

        var layout = ResponsiveLayoutSettings.FromWindowWidth(windowWidth);
        SidebarColumn.Width = new GridLength(layout.SidebarWidth);
        SidebarBorder.Padding = layout.IsSidebarCompact
            ? new Thickness(10, 18, 10, 14)
            : new Thickness(16, 20, 16, 16);

        AppIdentityText.Visibility = layout.IsSidebarCompact
            ? Visibility.Collapsed
            : Visibility.Visible;
        WorkflowHeading.Visibility = layout.IsSidebarCompact
            ? Visibility.Collapsed
            : Visibility.Visible;
        PowerToolsHeading.Visibility = layout.IsSidebarCompact
            ? Visibility.Collapsed
            : Visibility.Visible;
        PreferencesHeading.Visibility = layout.IsSidebarCompact
            ? Visibility.Collapsed
            : Visibility.Visible;
        ActiveFolderLabel.Visibility = layout.IsSidebarCompact
            ? Visibility.Collapsed
            : Visibility.Visible;
        ActiveFolderName.Visibility = layout.IsSidebarCompact
            ? Visibility.Collapsed
            : Visibility.Visible;
        ThemeToggleText.Visibility = layout.IsSidebarCompact
            ? Visibility.Collapsed
            : Visibility.Visible;
        SidebarChooseFolderButton.Content = layout.IsSidebarCompact
            ? "+"
            : "Choose Folder...";
        StepperPanel.Visibility = layout.IsSidebarCompact
            ? Visibility.Collapsed
            : Visibility.Visible;

        foreach (var (button, label) in _navLabels)
        {
            button.Content = layout.IsSidebarCompact ? string.Empty : label;
            button.ToolTip = layout.IsSidebarCompact
                ? label.Replace("_", string.Empty)
                : null;
        }

        var pageMargin = new Thickness(
            layout.PagePadding,
            layout.PagePadding - 4,
            layout.PagePadding,
            layout.PagePadding + 4);
        HomeContent.Margin = pageMargin;
        ReviewContent.Margin = pageMargin;
        SettingsContent.Margin = pageMargin;
        UtilitiesContent.Margin = pageMargin;
        AutomationContent.Margin = pageMargin;
        AboutContent.Margin = pageMargin;

        var gridMargin = new Thickness(
            layout.PagePadding,
            Math.Max(16, layout.PagePadding - 6),
            layout.PagePadding,
            Math.Max(18, layout.PagePadding - 4));
        PreviewContent.Margin = gridMargin;
        ResultsContent.Margin = gridMargin;

        if (layout.Mode == WindowLayoutMode.Compact)
        {
            HeroStatusColumn.Width = new GridLength(0);
            Grid.SetRow(HeroStatusPanel, 1);
            Grid.SetColumn(HeroStatusPanel, 0);
            HeroStatusPanel.Width = double.NaN;
            HeroStatusPanel.Margin = new Thickness(0, 22, 0, 0);
            HeroMainPanel.Margin = new Thickness(0);

            AboutVersionColumn.Width = new GridLength(0);
            Grid.SetRow(AboutVersionPanel, 1);
            Grid.SetColumn(AboutVersionPanel, 1);
            AboutVersionPanel.Margin = new Thickness(0, 18, 0, 0);
            AboutVersionPanel.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        }
        else
        {
            HeroStatusColumn.Width = GridLength.Auto;
            Grid.SetRow(HeroStatusPanel, 0);
            Grid.SetColumn(HeroStatusPanel, 1);
            HeroStatusPanel.Width = 308;
            HeroStatusPanel.Margin = new Thickness(0);
            HeroMainPanel.Margin = new Thickness(0, 0, 28, 0);

            AboutVersionColumn.Width = GridLength.Auto;
            Grid.SetRow(AboutVersionPanel, 0);
            Grid.SetColumn(AboutVersionPanel, 2);
            AboutVersionPanel.Margin = new Thickness(22, 0, 0, 0);
            AboutVersionPanel.HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch;
        }

        QuickFoldersGrid.Columns = layout.QuickFolderColumns;
        AutomationGrid.Columns = layout.AutomationColumns;
        AboutGrid.Columns = layout.Mode == WindowLayoutMode.Compact ? 1 : 2;
        FilterSearchBox.Width = layout.FilterSearchWidth;

        if (layout.ShowHomeInsightRail)
        {
            HomeInsightColumn.Width = new GridLength(380);
            Grid.SetRow(HomeMainPanel, 0);
            Grid.SetColumn(HomeMainPanel, 0);
            HomeMainPanel.Margin = new Thickness(0, 0, 16, 0);
            Grid.SetRow(HomeInsightPanel, 0);
            Grid.SetColumn(HomeInsightPanel, 1);
            HomeInsightPanel.Margin = new Thickness(0);
        }
        else
        {
            HomeInsightColumn.Width = new GridLength(0);
            Grid.SetRow(HomeMainPanel, 0);
            Grid.SetColumn(HomeMainPanel, 0);
            HomeMainPanel.Margin = new Thickness(0);
            Grid.SetRow(HomeInsightPanel, 1);
            Grid.SetColumn(HomeInsightPanel, 0);
            HomeInsightPanel.Margin = new Thickness(0, 16, 0, 0);
        }

    }

    private void EnsureDesignResourcesLoaded()
    {
        _ = PackUriHelper.UriSchemePack;

        if (Application.Current?.TryFindResource("PrimaryButtonStyle") is not null)
        {
            return;
        }

        Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/FileOrganizerPro;component/Themes/LightTheme.xaml", UriKind.Absolute)
        });
        Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/FileOrganizerPro;component/Themes/Icons.xaml", UriKind.Absolute)
        });
        Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/FileOrganizerPro;component/Themes/Controls.xaml", UriKind.Absolute)
        });

        Resources["BoolToVis"] = new BoolToVisibilityConverter();
        Resources["StringToVis"] = new StringToVisibilityConverter();
        Resources["PositiveIntToVis"] = new PositiveIntToVisibilityConverter();
        Resources["EnumToBool"] = new EnumToBoolConverter();
        Resources["EnumToVis"] = new EnumToVisibilityConverter();
        Resources["CategoryBadgeBrush"] = new CategoryBadgeBrushConverter();
        Resources["OutcomeBadgeBrush"] = new OutcomeBadgeBrushConverter();
        Resources["Equality"] = new EqualityConverter();
    }

    private void OnWindowDragEnter(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            DragDropOverlay.Visibility = Visibility.Visible;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }

        e.Handled = true;
    }

    private void OnWindowDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnWindowDragLeave(object sender, DragEventArgs e)
    {
        DragDropOverlay.Visibility = Visibility.Collapsed;
    }

    private async void OnWindowDrop(object sender, DragEventArgs e)
    {
        DragDropOverlay.Visibility = Visibility.Collapsed;

        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            return;
        }

        if (e.Data.GetData(DataFormats.FileDrop) is string[] droppedPaths &&
            DataContext is MainViewModel vm)
        {
            await vm.HandleDroppedPathsAsync(droppedPaths);
        }
    }

    private void OnPreviewGridSorting(object sender, DataGridSortingEventArgs e)
    {
        e.Handled = true;
        if (DataContext is not MainViewModel vm || string.IsNullOrWhiteSpace(e.Column.SortMemberPath))
        {
            return;
        }

        foreach (var col in ((DataGrid)sender).Columns)
        {
            if (!ReferenceEquals(col, e.Column))
            {
                col.SortDirection = null;
            }
        }

        vm.SortByFieldCommand.Execute(e.Column.SortMemberPath);
        e.Column.SortDirection = vm.SortDescending
            ? ListSortDirection.Descending
            : ListSortDirection.Ascending;
    }
}
