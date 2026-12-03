using System.IO;
using FileOrganizerPro.Core.Services;
using FileOrganizerPro.Tests.TestHelpers;

namespace FileOrganizerPro.Tests;

public sealed class PathSafetyTests
{
    [Fact]
    public void IsStrictlyWithinScope_PreventsSiblingPrefixAndTraversalEscapes()
    {
        using var workspace = new TempWorkspace();
        var scopeRoot = PathSafetyGuard.NormalizeDirectoryPath(workspace.SourceDirectory);
        var siblingSimilarPrefix = workspace.SourceDirectory + "_SiblingSecret";
        Directory.CreateDirectory(siblingSimilarPrefix);

        var insideFile = Path.Combine(workspace.SourceDirectory, "Documents", "report.pdf");
        var siblingFile = Path.Combine(siblingSimilarPrefix, "secret.pdf");
        var traversalFile = Path.Combine(workspace.SourceDirectory, "..", "OutsideScope", "escape.txt");

        Assert.True(PathSafetyGuard.IsStrictlyWithinScope(scopeRoot, insideFile));
        Assert.False(PathSafetyGuard.IsStrictlyWithinScope(scopeRoot, scopeRoot));
        Assert.False(PathSafetyGuard.IsStrictlyWithinScope(scopeRoot, siblingFile));
        Assert.False(PathSafetyGuard.IsStrictlyWithinScope(scopeRoot, traversalFile));
    }

    [Fact]
    public void ValidateSourceFolder_BlocksDriveRootAndProtectedAppDataFolder()
    {
        using var workspace = new TempWorkspace();
        var driveRoot = Path.GetPathRoot(workspace.RootDirectory)!;

        var rootResult = PathSafetyGuard.ValidateSourceFolder(driveRoot, workspace.AppDataDirectory);
        var appDataResult = PathSafetyGuard.ValidateSourceFolder(workspace.AppDataDirectory, workspace.AppDataDirectory);
        var validResult = PathSafetyGuard.ValidateSourceFolder(workspace.SourceDirectory, workspace.AppDataDirectory);

        Assert.False(rootResult.IsValid);
        Assert.False(appDataResult.IsValid);
        Assert.True(validResult.IsValid);
    }

    [Fact]
    public void IsProtectedAppPath_IdentifiesInternalJournalAndMarkerFiles()
    {
        using var workspace = new TempWorkspace();
        var journalInAppData = Path.Combine(workspace.AppDataDirectory, "journal.json");
        var markerInUserDir = Path.Combine(workspace.SourceDirectory, ".fileorganizerpro-journal.json");
        var regularUserJson = Path.Combine(workspace.SourceDirectory, "journal.json");

        Assert.True(PathSafetyGuard.IsProtectedAppPath(journalInAppData, workspace.AppDataDirectory));
        Assert.True(PathSafetyGuard.IsProtectedAppPath(markerInUserDir, workspace.AppDataDirectory));
        Assert.False(PathSafetyGuard.IsProtectedAppPath(regularUserJson, workspace.AppDataDirectory));
    }

    [Fact]
    public void ResolveUniqueDestinationPath_GeneratesSequentialSafeNamesWithoutCollisions()
    {
        using var workspace = new TempWorkspace();
        var targetDir = Path.Combine(workspace.SourceDirectory, "Documents");
        Directory.CreateDirectory(targetDir);

        File.WriteAllText(Path.Combine(targetDir, "budget.xlsx"), "existing");
        File.WriteAllText(Path.Combine(targetDir, "budget (1).xlsx"), "existing-1");

        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Path.Combine(targetDir, "budget (2).xlsx")
        };

        var resolved = PathSafetyGuard.ResolveUniqueDestinationPath(targetDir, "budget.xlsx", reserved);

        Assert.Equal("budget (3).xlsx", Path.GetFileName(resolved));
    }
}
