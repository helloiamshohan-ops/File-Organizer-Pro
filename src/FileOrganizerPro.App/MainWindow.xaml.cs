using System.ComponentModel;
using System.IO.Packaging;
using System.Windows;
using System.Windows.Controls;
using FileOrganizerPro.App.Converters;
using FileOrganizerPro.App.ViewModels;

namespace FileOrganizerPro.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        EnsureDesignResourcesLoaded();
        InitializeComponent();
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
