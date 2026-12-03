using System.IO;
using FileOrganizerPro.Core.Models;
using FileOrganizerPro.Core.Services;
using FileOrganizerPro.Tests.TestHelpers;

namespace FileOrganizerPro.Tests;

public sealed class PreviewAndFilterTests
{
    [Fact]
    public async Task BuildPreviewPlan_NeverModifiesFilesOrCreatesDestinationDirectories()
    {
        using var workspace = new TempWorkspace();
        var photoPath = workspace.CreateSourceFile("family.jpg", "jpeg-bytes");
        var docPath = workspace.CreateSourceFile("tax.pdf", "pdf-bytes");

        var planner = new OrganizationPlanner();
        var plan = await planner.BuildPreviewPlanAsync(new ScanOptions
        {
            SourceFolderPath = workspace.SourceDirectory,
            IncludeSubfolders = false,
            OperationMode = OperationMode.Move,
            CollisionPolicy = CollisionPolicy.Rename,
            CategoryRules = DefaultRulesProvider.CreateDefaultRules(),
            ProtectedAppDataPath = workspace.AppDataDirectory
        });

        Assert.Equal(2, plan.ActionableCount);
        Assert.True(File.Exists(photoPath));
        Assert.True(File.Exists(docPath));
        Assert.False(Directory.Exists(Path.Combine(workspace.SourceDirectory, "Images")));
        Assert.False(Directory.Exists(Path.Combine(workspace.SourceDirectory, "Documents")));
    }

    [Fact]
    public async Task BuildPreviewPlan_RecursiveMode_IncludesSubfoldersButSkipsDestinationCategoryFolders()
    {
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("top.png", "img1");
        workspace.CreateSourceFile(Path.Combine("CameraImports", "subphoto.png"), "img2");
        workspace.CreateSourceFile(Path.Combine("Images", "already_sorted.png"), "img3");

        var planner = new OrganizationPlanner();

        var nonRecursive = await planner.BuildPreviewPlanAsync(new ScanOptions
        {
            SourceFolderPath = workspace.SourceDirectory,
            IncludeSubfolders = false,
            CategoryRules = DefaultRulesProvider.CreateDefaultRules(),
            ProtectedAppDataPath = workspace.AppDataDirectory
        });

        var recursive = await planner.BuildPreviewPlanAsync(new ScanOptions
        {
            SourceFolderPath = workspace.SourceDirectory,
            IncludeSubfolders = true,
            CategoryRules = DefaultRulesProvider.CreateDefaultRules(),
            ProtectedAppDataPath = workspace.AppDataDirectory
        });

        Assert.Single(nonRecursive.Items);
        Assert.Equal(2, recursive.Items.Count);
        Assert.Equal(1, recursive.ExcludedDestinationFoldersCount);
        Assert.DoesNotContain(recursive.Items, i => i.FileName == "already_sorted.png");
    }

    [Fact]
    public async Task BuildPreviewPlan_SkipsSymbolicLinksPointingOutsideScope()
    {
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("normal.txt", "safe");
        var outsideFile = Path.Combine(workspace.ExternalOutsideDirectory, "outside-secret.txt");
        File.WriteAllText(outsideFile, "do-not-touch");

        var symlinkPath = Path.Combine(workspace.SourceDirectory, "linked-secret.txt");
        bool symlinkCreated;
        try
        {
            File.CreateSymbolicLink(symlinkPath, outsideFile);
            symlinkCreated = true;
        }
        catch (IOException)
        {
            // Standard non-elevated Windows accounts without Developer Mode may block creating symlinks.
            symlinkCreated = false;
        }

        if (!symlinkCreated)
        {
            return;
        }

        var planner = new OrganizationPlanner();
        var plan = await planner.BuildPreviewPlanAsync(new ScanOptions
        {
            SourceFolderPath = workspace.SourceDirectory,
            IncludeSubfolders = true,
            CategoryRules = DefaultRulesProvider.CreateDefaultRules(),
            ProtectedAppDataPath = workspace.AppDataDirectory
        });

        var linkItem = Assert.Single(plan.Items, i => i.FileName == "linked-secret.txt");
        Assert.Equal(PlannedActionType.SkipSymbolicLink, linkItem.PlannedAction);
        Assert.False(linkItem.WillChangeDisk);
        Assert.True(File.Exists(outsideFile));
    }

    [Fact]
    public async Task BuildPreviewPlan_DetectDuplicates_FindsExactSha256MatchesWithoutDeletingAnything()
    {
        using var workspace = new TempWorkspace();
        var copyA = workspace.CreateSourceFile("receipt_1.pdf", "EXACT-SAME-PDF-PAYLOAD-12345");
        var copyB = workspace.CreateSourceFile("receipt_copy.pdf", "EXACT-SAME-PDF-PAYLOAD-12345");
        var distinct = workspace.CreateSourceFile("different.pdf", "DIFFERENT-PAYLOAD-99999");

        var planner = new OrganizationPlanner();
        var plan = await planner.BuildPreviewPlanAsync(new ScanOptions
        {
            SourceFolderPath = workspace.SourceDirectory,
            DetectDuplicates = true,
            CategoryRules = DefaultRulesProvider.CreateDefaultRules(),
            ProtectedAppDataPath = workspace.AppDataDirectory
        });

        Assert.Equal(2, plan.DuplicateFileCount);
        Assert.Equal(1, plan.DuplicateGroupCount);
        Assert.True(File.Exists(copyA));
        Assert.True(File.Exists(copyB));
        Assert.True(File.Exists(distinct));

        var dupItems = plan.Items.Where(i => i.IsExactDuplicate).ToList();
        Assert.Equal(2, dupItems.Count);
        Assert.Equal(dupItems[0].Sha256Hash, dupItems[1].Sha256Hash);
    }

    [Fact]
    public async Task PreviewQueryService_FiltersByCategoryExtensionSearchSizeDateAndSorting()
    {
        using var workspace = new TempWorkspace();
        var nowUtc = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);

        workspace.CreateSourceFile("alpha.pdf", new string('A', 200), nowUtc.AddHours(-2));
        workspace.CreateSourceFile("zeta_report.pdf", new string('B', 500), nowUtc.AddDays(-20));
        var largeImg = workspace.CreateSourceBinaryFile("poster.png", 2 * 1024 * 1024);
        File.SetLastWriteTimeUtc(largeImg, nowUtc.AddDays(-400));

        var planner = new OrganizationPlanner();
        var plan = await planner.BuildPreviewPlanAsync(new ScanOptions
        {
            SourceFolderPath = workspace.SourceDirectory,
            CategoryRules = DefaultRulesProvider.CreateDefaultRules(),
            ProtectedAppDataPath = workspace.AppDataDirectory
        });

        var docsOnly = PreviewQueryService.Apply(plan.Items, new PreviewFilterCriteria
        {
            CategoryFilter = "Documents",
            SortField = PreviewSortField.FileName,
            SortDescending = true
        }, nowUtc);

        Assert.Equal(2, docsOnly.Count);
        Assert.Equal("zeta_report.pdf", docsOnly[0].FileName);
        Assert.Equal("alpha.pdf", docsOnly[1].FileName);

        var largeOldOnly = PreviewQueryService.Apply(plan.Items, new PreviewFilterCriteria
        {
            ExtensionFilter = "png",
            SizePreset = SizeFilterPreset.From1MBTo50MB,
            DatePreset = DateFilterPreset.OlderThanOneYear
        }, nowUtc);

        var singleMatch = Assert.Single(largeOldOnly);
        Assert.Equal("poster.png", singleMatch.FileName);

        var searchFiltered = PreviewQueryService.Apply(plan.Items, new PreviewFilterCriteria
        {
            SearchQuery = "zeta"
        }, nowUtc);

        Assert.Single(searchFiltered);
        Assert.Equal("zeta_report.pdf", searchFiltered[0].FileName);
    }
}
