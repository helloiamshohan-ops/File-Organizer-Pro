using System.IO;
using System.IO.Packaging;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FileOrganizerPro.App;
using FileOrganizerPro.App.Services;
using FileOrganizerPro.App.ViewModels;
using FileOrganizerPro.Core.Models;
using FileOrganizerPro.Core.Services;
using FileOrganizerPro.Tests.TestHelpers;

namespace FileOrganizerPro.Tests;

public sealed class ViewModelAndUiLayoutTests
{
    private sealed class FakeDialogService : IDialogService
    {
        public string? NextPickedFolder { get; set; }

        public string? NextCsvSavePath { get; set; }

        public bool ConfirmResponse { get; set; } = true;

        public List<string> OpenedFolders { get; } = [];

        public string? PickFolder(string? initialDirectory = null) => NextPickedFolder;

        public string? PickOpenFile(string? filter = null) => null;

        public string? PickSaveCsvPath(string suggestedFileName) => NextCsvSavePath;

        public bool Confirm(string title, string message, bool isDestructiveWarning = false) => ConfirmResponse;

        public void OpenFolderInExplorer(string folderPath) => OpenedFolders.Add(folderPath);
    }

    [Fact]
    public async Task MainViewModel_EndToEndUserJourney_PreviewReviewExecuteCsvAndUndo()
    {
        using var workspace = new TempWorkspace();
        var photo = workspace.CreateSourceFile("portrait.jpg", "img-bytes");
        var doc = workspace.CreateSourceFile("resume.pdf", "doc-bytes");

        var settingsService = new SettingsService(workspace.AppDataDirectory);
        var journalService = new OperationJournalService(workspace.AppDataDirectory);
        var logger = new LocalDiagnosticLogger(workspace.AppDataDirectory);
        var dialogs = new FakeDialogService
        {
            NextPickedFolder = workspace.SourceDirectory,
            NextCsvSavePath = Path.Combine(workspace.RootDirectory, "exported-report.csv"),
            ConfirmResponse = true
        };

        var vm = new MainViewModel(settingsService, journalService, logger, dialogs);
        await vm.InitializeAsync();

        // Customize Images destination folder name in Settings -> "Photos"
        var imagesRule = vm.EditableRules.First(r => r.CategoryName == "Images");
        imagesRule.DestinationFolderName = "Photos";
        await vm.SaveSettingsCommand.ExecuteAsync();
        Assert.Null(vm.SettingsErrorMessage);

        // Step 1 & 2: Choose folder -> automatically enters read-only Preview
        await vm.ChooseFolderCommand.ExecuteAsync();
        Assert.Equal(NavigationSection.Preview, vm.CurrentSection);
        Assert.True(vm.HasPlan);
        Assert.Equal(2, vm.ActionableCount);
        Assert.True(File.Exists(photo));
        Assert.True(File.Exists(doc));

        // Verify Replace confirmation gate blocks execution until explicitly checked
        vm.SelectedCollisionPolicy = CollisionPolicy.Replace;
        Assert.True(vm.IsPreviewOutdated);
        await vm.RunPreviewCommand.ExecuteAsync();
        vm.ProceedToReviewCommand.Execute(null);
        Assert.Equal(NavigationSection.ReviewAndOrganize, vm.CurrentSection);
        Assert.False(vm.StartOrganizationCommand.CanExecute(null));

        // Switch back to safe Rename default, refresh preview, review, and execute
        vm.SelectedCollisionPolicy = CollisionPolicy.Rename;
        await vm.RunPreviewCommand.ExecuteAsync();
        vm.ProceedToReviewCommand.Execute(null);
        Assert.True(vm.StartOrganizationCommand.CanExecute(null));

        await vm.StartOrganizationCommand.ExecuteAsync();

        Assert.Equal(NavigationSection.ResultsAndUndo, vm.CurrentSection);
        Assert.True(vm.LatestRunIsAllSuccess);
        Assert.True(File.Exists(Path.Combine(workspace.SourceDirectory, "Photos", "portrait.jpg")));
        Assert.True(File.Exists(Path.Combine(workspace.SourceDirectory, "Documents", "resume.pdf")));

        // Export CSV Report
        await vm.ExportCsvReportCommand.ExecuteAsync();
        Assert.True(File.Exists(dialogs.NextCsvSavePath!));

        // Undo Most Recent Operation
        Assert.True(vm.UndoEligibility.CanUndo);
        await vm.UndoLastOperationCommand.ExecuteAsync();
        Assert.True(File.Exists(photo));
        Assert.True(File.Exists(doc));
    }

    [Fact]
    public async Task MainViewModel_HandleDroppedPaths_AcceptsFolderAndGuidesOnLooseFile()
    {
        using var workspace = new TempWorkspace();
        var file = workspace.CreateSourceFile("item.zip", "archive");

        var vm = new MainViewModel(
            new SettingsService(workspace.AppDataDirectory),
            new OperationJournalService(workspace.AppDataDirectory),
            new LocalDiagnosticLogger(workspace.AppDataDirectory),
            new FakeDialogService());
        await vm.InitializeAsync();

        await vm.HandleDroppedPathsAsync([file]);
        Assert.False(vm.HasPlan);
        Assert.NotNull(vm.FolderStatusError);

        await vm.HandleDroppedPathsAsync([workspace.SourceDirectory]);
        Assert.True(vm.HasPlan);
        Assert.Equal(NavigationSection.Preview, vm.CurrentSection);
        Assert.Equal(1, vm.ActionableCount);
    }

    [Fact]
    public void MainWindow_WpfLayoutThemesAndAccessibility_ValidAcrossCommonWindowSizes()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        ExceptionDispatchInfo? capturedException = null;

        var staThread = new Thread(() =>
        {
            try
            {
                _ = PackUriHelper.UriSchemePack;

                using var workspace = new TempWorkspace();
                workspace.CreateSourceFile("sample.png", "image");

                var vm = new MainViewModel(
                    new SettingsService(workspace.AppDataDirectory),
                    new OperationJournalService(workspace.AppDataDirectory),
                    new LocalDiagnosticLogger(workspace.AppDataDirectory),
                    new FakeDialogService());
                vm.InitializeAsync().GetAwaiter().GetResult();

                var window = new MainWindow
                {
                    DataContext = vm
                };

                var rootLayout = Assert.IsAssignableFrom<FrameworkElement>(window.Content);

                (double Width, double Height)[] commonSizes =
                [
                    (1180, 760),
                    (1024, 640),
                    (860, 580),
                    (1440, 900),
                    (1920, 1080),
                    (2560, 1080)
                ];

                NavigationSection[] allSections =
                [
                    NavigationSection.Home,
                    NavigationSection.Preview,
                    NavigationSection.ReviewAndOrganize,
                    NavigationSection.ResultsAndUndo,
                    NavigationSection.Utilities,
                    NavigationSection.Automation,
                    NavigationSection.Settings,
                    NavigationSection.About
                ];

                foreach (var theme in new[] { AppTheme.Light, AppTheme.Dark })
                {
                    ThemeManager.ApplyTheme(theme, window.Resources);

                    foreach (var (width, height) in commonSizes)
                    {
                        window.Width = width;
                        window.Height = height;

                        foreach (var section in allSections)
                        {
                            vm.CurrentSection = section;
                            rootLayout.Measure(new Size(width, height));
                            rootLayout.Arrange(new Rect(0, 0, width, height));
                            rootLayout.UpdateLayout();

                            Assert.Equal(width, rootLayout.ActualWidth);
                            Assert.Equal(height, rootLayout.ActualHeight);
                            AssertNoCrushedInteractiveControls(rootLayout, section, width, height);
                        }
                    }
                }

                // Render visual bitmap at normal and minimum window dimensions to verify full WPF drawing pipeline
                foreach (var (w, h) in new[] { (1180, 760), (860, 580) })
                {
                    rootLayout.Measure(new Size(w, h));
                    rootLayout.Arrange(new Rect(0, 0, w, h));
                    rootLayout.UpdateLayout();

                    var bitmap = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                    bitmap.Render(rootLayout);
                    Assert.Equal(w, bitmap.PixelWidth);
                    Assert.Equal(h, bitmap.PixelHeight);
                }

                // Verify screen-reader AutomationProperties.Name labels exist across visual tree
                vm.CurrentSection = NavigationSection.Home;
                rootLayout.UpdateLayout();
                var labeledElements = CountLabeledAccessibleElements(rootLayout);
                Assert.True(labeledElements >= 8, $"Expected at least 8 accessible labeled controls, found {labeledElements}.");

                // Fullscreen dashboard content must stretch instead of leaving
                // a large empty area on the right.
                vm.CurrentSection = NavigationSection.Home;
                rootLayout.Measure(new Size(1920, 1080));
                rootLayout.Arrange(new Rect(0, 0, 1920, 1080));
                rootLayout.UpdateLayout();
                var homeContent = Assert.IsAssignableFrom<FrameworkElement>(window.FindName("HomeContent"));
                Assert.True(homeContent.ActualWidth > 1500,
                    $"Home content should use fullscreen width, but was {homeContent.ActualWidth:0.#}px.");

                // Verify About credit text
                Assert.Equal("Created by Shohan Khan", vm.CreatorCredit);
            }
            catch (Exception ex)
            {
                capturedException = ExceptionDispatchInfo.Capture(ex);
            }
        });

        staThread.SetApartmentState(ApartmentState.STA);
        staThread.Start();
        staThread.Join();

        capturedException?.Throw();
    }

    private static void AssertNoCrushedInteractiveControls(
        DependencyObject current,
        NavigationSection section,
        double windowWidth,
        double windowHeight)
    {
        if (current is UIElement ui && ui.Visibility != Visibility.Visible)
        {
            return;
        }

        if (current is TextBox or ComboBox or Button)
        {
            var fe = (FrameworkElement)current;
            if (fe.ActualWidth > 0)
            {
                Assert.True(
                    fe.ActualWidth >= 48 && fe.ActualHeight >= 26,
                    $"Control {fe.GetType().Name} ('{AutomationProperties.GetName(fe)}') crushed to {fe.ActualWidth:0.#}x{fe.ActualHeight:0.#} in {section} at {windowWidth}x{windowHeight}.");
            }
        }

        var count = VisualTreeHelper.GetChildrenCount(current);
        for (var i = 0; i < count; i++)
        {
            AssertNoCrushedInteractiveControls(
                VisualTreeHelper.GetChild(current, i),
                section,
                windowWidth,
                windowHeight);
        }
    }

    private static int CountLabeledAccessibleElements(DependencyObject root)
    {
        var count = 0;
        var childrenCount = VisualTreeHelper.GetChildrenCount(root);

        for (var i = 0; i < childrenCount; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            var automationName = AutomationProperties.GetName(child);
            if (!string.IsNullOrWhiteSpace(automationName))
            {
                count++;
            }

            count += CountLabeledAccessibleElements(child);
        }

        return count;
    }
}
