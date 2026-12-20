using System.IO;
using FileOrganizerPro.App.Services;
using FileOrganizerPro.App.ViewModels;
using FileOrganizerPro.Core.Models;
using FileOrganizerPro.Core.Services;
using FileOrganizerPro.Tests.TestHelpers;

namespace FileOrganizerPro.Tests;

public sealed class ResponsiveAndAutomationTests
{
    [Theory]
    [InlineData(860, WindowLayoutMode.Compact, true, false)]
    [InlineData(1180, WindowLayoutMode.Standard, false, false)]
    [InlineData(1920, WindowLayoutMode.Wide, false, true)]
    [InlineData(2560, WindowLayoutMode.Ultrawide, false, true)]
    public void ResponsiveLayout_UsesFullWidthAtEverySize(
        double width,
        WindowLayoutMode expectedMode,
        bool expectedCompactSidebar,
        bool expectedInsightRail)
    {
        var layout = ResponsiveLayoutSettings.FromWindowWidth(width);

        Assert.Equal(expectedMode, layout.Mode);
        Assert.Equal(expectedCompactSidebar, layout.IsSidebarCompact);
        Assert.Equal(expectedInsightRail, layout.ShowHomeInsightRail);
        Assert.True(layout.SidebarWidth < width / 2);
        Assert.True(layout.PagePadding >= 20);
    }

    [Fact]
    public void WindowsStartupCommand_QuotesPathAndCanStartMinimized()
    {
        var command = WindowsStartupService.BuildCommand(
            @"C:\Program Files\File Organizer Pro\FileOrganizerPro.exe",
            startMinimizedToTray: true);

        Assert.Equal(
            "\"C:\\Program Files\\File Organizer Pro\\FileOrganizerPro.exe\" --minimized",
            command);
    }

    [Fact]
    public async Task ScheduledAutoOrganize_MultipleFolders_NeverOverwrites()
    {
        using var workspace = new TempWorkspace();
        var secondFolder = Path.Combine(workspace.RootDirectory, "SecondFolder");
        Directory.CreateDirectory(secondFolder);
        Directory.CreateDirectory(Path.Combine(workspace.SourceDirectory, "Images"));

        var oldPhoto = workspace.CreateSourceFile(
            "photo.jpg",
            "new-photo",
            DateTime.UtcNow.AddHours(-2));
        var existingPhoto = Path.Combine(workspace.SourceDirectory, "Images", "photo.jpg");
        await File.WriteAllTextAsync(existingPhoto, "existing-photo");

        var secondFile = Path.Combine(secondFolder, "notes.pdf");
        await File.WriteAllTextAsync(secondFile, "notes");
        File.SetLastWriteTimeUtc(secondFile, DateTime.UtcNow.AddHours(-2));

        using var watchService = new FolderWatchService();
        var journal = new OperationJournalService(workspace.AppDataDirectory);
        using var scheduler = new InAppScheduleService(
            watchService,
            new OrganizationPlanner(),
            new OrganizationExecutor(journal),
            journal,
            new InAppScheduleConfig
            {
                IsEnabled = true,
                FolderPaths = [workspace.SourceDirectory, secondFolder],
                IntervalMinutes = 30,
                ActionMode = ScheduleActionMode.RunSafeNonOverwritingProfile,
                CollisionPolicy = CollisionPolicy.Replace,
                MinimumFileAgeMinutes = 2,
                UseQuietHours = false,
                RunOnStartup = false
            },
            protectedAppDataPath: workspace.AppDataDirectory);

        var result = await scheduler.RunNowAsync();

        Assert.True(result.Ran);
        Assert.True(result.WasAutoOrganize);
        Assert.Equal(2, result.FolderCount);
        Assert.Equal(2, result.OrganizedCount);
        Assert.False(File.Exists(oldPhoto));
        Assert.Equal("existing-photo", await File.ReadAllTextAsync(existingPhoto));
        Assert.True(File.Exists(Path.Combine(workspace.SourceDirectory, "Images", "photo (1).jpg")));
        Assert.True(File.Exists(Path.Combine(secondFolder, "Documents", "notes.pdf")));
    }

    [Fact]
    public async Task ScheduledReviewOnly_DoesNotMoveFiles()
    {
        using var workspace = new TempWorkspace();
        var file = workspace.CreateSourceFile(
            "report.pdf",
            "report",
            DateTime.UtcNow.AddHours(-1));

        using var watchService = new FolderWatchService();
        var journal = new OperationJournalService(workspace.AppDataDirectory);
        using var scheduler = new InAppScheduleService(
            watchService,
            new OrganizationPlanner(),
            new OrganizationExecutor(journal),
            journal,
            new InAppScheduleConfig
            {
                IsEnabled = true,
                FolderPaths = [workspace.SourceDirectory],
                ActionMode = ScheduleActionMode.QueueForReviewOnly,
                MinimumFileAgeMinutes = 0,
                UseQuietHours = false,
                RunOnStartup = false
            },
            protectedAppDataPath: workspace.AppDataDirectory);

        var result = await scheduler.RunNowAsync();

        Assert.True(result.Ran);
        Assert.False(result.WasAutoOrganize);
        Assert.Equal(0, result.OrganizedCount);
        Assert.True(File.Exists(file));
    }

    [Fact]
    public async Task Planner_MinimumFileAge_ProtectsRecentlyModifiedFiles()
    {
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("downloading.zip", "partial", DateTime.UtcNow);
        workspace.CreateSourceFile("ready.zip", "complete", DateTime.UtcNow.AddHours(-1));

        var planner = new OrganizationPlanner();
        var plan = await planner.BuildPreviewPlanAsync(new ScanOptions
        {
            SourceFolderPath = workspace.SourceDirectory,
            MinimumFileAgeMinutes = 5,
            CategoryRules = DefaultRulesProvider.CreateDefaultRules(),
            AdvancedRules = DefaultRulesProvider.CreateDefaultAdvancedRules(),
            ProtectedAppDataPath = workspace.AppDataDirectory
        });

        Assert.Equal(1, plan.ActionableCount);
        Assert.Contains(plan.Items, item =>
            item.FileName == "downloading.zip" &&
            item.PlannedAction == PlannedActionType.SkipFilteredOut);
    }
}
