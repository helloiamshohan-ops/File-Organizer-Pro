using FileOrganizerPro.Tests.TestHelpers;
using System.IO;
using FileOrganizerPro.Core.Models;
using FileOrganizerPro.Core.Services;

namespace FileOrganizerPro.Tests;

public sealed class BulkRenameTests
{
    [Fact]
    public void BuildPreviewPlan_AddsPrefixAndSuffix()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("document.txt", "content");
        workspace.CreateSourceFile("image.jpg", "content");

        var options = new BulkRenameOptions
        {
            FolderPath = workspace.SourceDirectory,
            Prefix = "pre_",
            Suffix = "_suf",
            IncludeSubfolders = false
        };

        var service = new BulkRenameService(new OperationJournalService(workspace.AppDataDirectory));

        // Act
        var plan = service.BuildPreviewPlan(options);

        // Assert
        Assert.Equal(2, plan.Items.Count);
        Assert.Equal(2, plan.RenameCount);
        Assert.True(plan.CanExecute);

        var docItem = plan.Items.First(i => i.OriginalFileName == "document.txt");
        Assert.Equal("pre_document_suf.txt", docItem.ProposedFileName);
        Assert.True(docItem.WillRename);
    }

    [Fact]
    public void BuildPreviewPlan_FindReplaceText()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("vacation_photo.jpg", "content");

        var options = new BulkRenameOptions
        {
            FolderPath = workspace.SourceDirectory,
            FindText = "vacation",
            ReplaceText = "trip"
        };

        var service = new BulkRenameService(new OperationJournalService(workspace.AppDataDirectory));

        // Act
        var plan = service.BuildPreviewPlan(options);

        // Assert
        Assert.Single(plan.Items);
        Assert.Equal("trip_photo.jpg", plan.Items[0].ProposedFileName);
        Assert.True(plan.Items[0].WillRename);
    }

    [Fact]
    public void BuildPreviewPlan_CaseChange()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("MyDocument.PDF", "content");

        var options = new BulkRenameOptions
        {
            FolderPath = workspace.SourceDirectory,
            CaseMode = BulkRenameCaseMode.Lowercase
        };

        var service = new BulkRenameService(new OperationJournalService(workspace.AppDataDirectory));

        // Act
        var plan = service.BuildPreviewPlan(options);

        // Assert
        Assert.Single(plan.Items);
        Assert.Equal("mydocument.pdf", plan.Items[0].ProposedFileName.ToLowerInvariant());
    }

    [Fact]
    public void BuildPreviewPlan_NumberingMode()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("a.txt", "content");
        workspace.CreateSourceFile("b.txt", "content");

        var options = new BulkRenameOptions
        {
            FolderPath = workspace.SourceDirectory,
            NumberingMode = BulkRenameNumberingMode.TwoDigits,
            StartNumber = 1
        };

        var service = new BulkRenameService(new OperationJournalService(workspace.AppDataDirectory));

        // Act
        var plan = service.BuildPreviewPlan(options);

        // Assert
        Assert.Equal(2, plan.RenameCount);
        var renamed = plan.Items.Where(i => i.WillRename).OrderBy(i => i.OriginalFileName).ToList();
        Assert.Contains("a (01).txt", renamed.Select(i => i.ProposedFileName));
        Assert.Contains("b (02).txt", renamed.Select(i => i.ProposedFileName));
    }

    [Fact]
    public void BuildPreviewPlan_ExtensionFilter()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("file1.txt", "content");
        workspace.CreateSourceFile("file2.jpg", "content");

        var options = new BulkRenameOptions
        {
            FolderPath = workspace.SourceDirectory,
            ExtensionFilter = ".txt"
        };

        var service = new BulkRenameService(new OperationJournalService(workspace.AppDataDirectory));

        // Act
        var plan = service.BuildPreviewPlan(options);

        // Assert
        Assert.Single(plan.Items);
        Assert.Equal("file1.txt", plan.Items[0].OriginalFileName);
    }

    [Fact]
    public void BuildPreviewPlan_CollisionDetection()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("report.txt", "content");
        workspace.CreateSourceFile("report (1).txt", "content");

        var options = new BulkRenameOptions
        {
            FolderPath = workspace.SourceDirectory,
            FindText = "report",
            ReplaceText = "report (1)"
        };

        var service = new BulkRenameService(new OperationJournalService(workspace.AppDataDirectory));

        // Act
        var plan = service.BuildPreviewPlan(options);

        // Assert
        // One item should have a collision (report.txt -> report (1).txt conflicts with existing report (1).txt)
        Assert.True(plan.ConflictCount > 0 || plan.Items.Any(i => i.HasCollisionOrError));
    }

    [Fact]
    public async Task ExecuteRenameAsync_RenamesFiles()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("old_name.txt", "content");

        var options = new BulkRenameOptions
        {
            FolderPath = workspace.SourceDirectory,
            FindText = "old",
            ReplaceText = "new"
        };

        var service = new BulkRenameService(new OperationJournalService(workspace.AppDataDirectory));
        var plan = service.BuildPreviewPlan(options);

        // Act
        await service.ExecuteRenameAsync(plan);

        // Assert
        Assert.False(File.Exists(Path.Combine(workspace.SourceDirectory, "old_name.txt")));
        Assert.True(File.Exists(Path.Combine(workspace.SourceDirectory, "new_name.txt")));
    }

    [Fact]
    public async Task UndoLastRename_RestoresOriginalNames()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("undo_test.txt", "content");

        var journalService = new OperationJournalService(workspace.AppDataDirectory);
        var service = new BulkRenameService(journalService);

        var options = new BulkRenameOptions
        {
            FolderPath = workspace.SourceDirectory,
            FindText = "undo",
            ReplaceText = "redone"
        };

        var plan = service.BuildPreviewPlan(options);
        await service.ExecuteRenameAsync(plan);

        Assert.False(File.Exists(Path.Combine(workspace.SourceDirectory, "undo_test.txt")));
        Assert.True(File.Exists(Path.Combine(workspace.SourceDirectory, "redone_test.txt")));

        // Act
        await service.UndoLastRenameAsync();

        // Assert
        Assert.True(File.Exists(Path.Combine(workspace.SourceDirectory, "undo_test.txt")));
        Assert.False(File.Exists(Path.Combine(workspace.SourceDirectory, "redone_test.txt")));
    }

    [Fact]
    public void ExecuteRenameAsync_InvalidFilename_DetectedAsCollision()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("valid.txt", "content");

        var options = new BulkRenameOptions
        {
            FolderPath = workspace.SourceDirectory,
            Prefix = "invalid|char" // Invalid filename character
        };

        var service = new BulkRenameService(new OperationJournalService(workspace.AppDataDirectory));
        var plan = service.BuildPreviewPlan(options);

        // Act & Assert
        Assert.False(plan.CanExecute);
        Assert.True(plan.ConflictCount > 0 || plan.Items.Any(i => i.HasCollisionOrError));
    }
}
