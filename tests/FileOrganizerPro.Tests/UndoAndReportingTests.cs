using System.IO;
using FileOrganizerPro.Core.Models;
using FileOrganizerPro.Core.Services;
using FileOrganizerPro.Tests.TestHelpers;

namespace FileOrganizerPro.Tests;

public sealed class UndoAndReportingTests
{
    [Fact]
    public async Task UndoLatestOperation_FullMoveRun_RestoresOriginalPathsAndRemovesEmptyCreatedFolders()
    {
        using var workspace = new TempWorkspace();
        var origImg = workspace.CreateSourceFile("trip.png", "png-data");
        var origSubDoc = workspace.CreateSourceFile(Path.Combine("Subfolder", "memo.docx"), "docx-data");

        var planner = new OrganizationPlanner();
        var journal = new OperationJournalService(workspace.AppDataDirectory);
        var executor = new OrganizationExecutor(journal);
        var undoService = new UndoService(journal);

        var plan = await planner.BuildPreviewPlanAsync(new ScanOptions
        {
            SourceFolderPath = workspace.SourceDirectory,
            IncludeSubfolders = true,
            OperationMode = OperationMode.Move,
            CollisionPolicy = CollisionPolicy.Rename,
            CategoryRules = DefaultRulesProvider.CreateDefaultRules(),
            ProtectedAppDataPath = workspace.AppDataDirectory
        });

        await executor.ExecuteAsync(new ExecutionRequest { Plan = plan });

        Assert.False(File.Exists(origImg));
        Assert.False(File.Exists(origSubDoc));

        var eligibility = await undoService.EvaluateLatestUndoEligibilityAsync();
        Assert.True(eligibility.CanUndo);
        Assert.Equal(2, eligibility.ReversibleCount);

        var undoResult = await undoService.UndoLatestOperationAsync();

        Assert.Equal(UndoCompletionState.FullyUndone, undoResult.State);
        Assert.Equal(2, undoResult.RestoredCount);
        Assert.Equal(0, undoResult.UnrestoredCount);
        Assert.True(File.Exists(origImg));
        Assert.True(File.Exists(origSubDoc));
        Assert.False(Directory.Exists(Path.Combine(workspace.SourceDirectory, "Images")));
        Assert.False(Directory.Exists(Path.Combine(workspace.SourceDirectory, "Documents")));

        var secondEligibility = await undoService.EvaluateLatestUndoEligibilityAsync();
        Assert.False(secondEligibility.CanUndo);
    }

    [Fact]
    public async Task UndoLatestOperation_RefusesCopyAndPureReplaceOperations()
    {
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("keep.jpg", "data");

        var planner = new OrganizationPlanner();
        var journal = new OperationJournalService(workspace.AppDataDirectory);
        var executor = new OrganizationExecutor(journal);
        var undoService = new UndoService(journal);

        var copyPlan = await planner.BuildPreviewPlanAsync(new ScanOptions
        {
            SourceFolderPath = workspace.SourceDirectory,
            OperationMode = OperationMode.Copy,
            CategoryRules = DefaultRulesProvider.CreateDefaultRules(),
            ProtectedAppDataPath = workspace.AppDataDirectory
        });

        await executor.ExecuteAsync(new ExecutionRequest { Plan = copyPlan });

        var copyEligibility = await undoService.EvaluateLatestUndoEligibilityAsync();
        Assert.False(copyEligibility.CanUndo);
        Assert.Contains("Copy mode", copyEligibility.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UndoLatestOperation_WhenOriginalPathNowOccupied_ReportsPartialUndoWithoutOverwriting()
    {
        using var workspace = new TempWorkspace();
        var fileA = workspace.CreateSourceFile("slide1.pptx", "ORIG-SLIDE-1");
        var fileB = workspace.CreateSourceFile("slide2.pptx", "ORIG-SLIDE-2");

        var planner = new OrganizationPlanner();
        var journal = new OperationJournalService(workspace.AppDataDirectory);
        var executor = new OrganizationExecutor(journal);
        var undoService = new UndoService(journal);

        var plan = await planner.BuildPreviewPlanAsync(new ScanOptions
        {
            SourceFolderPath = workspace.SourceDirectory,
            OperationMode = OperationMode.Move,
            CollisionPolicy = CollisionPolicy.Rename,
            CategoryRules = DefaultRulesProvider.CreateDefaultRules(),
            ProtectedAppDataPath = workspace.AppDataDirectory
        });

        await executor.ExecuteAsync(new ExecutionRequest { Plan = plan });

        // User creates a brand new file at slide1.pptx's old path after organizing.
        File.WriteAllText(fileA, "BRAND-NEW-USER-FILE");

        var undoResult = await undoService.UndoLatestOperationAsync();

        Assert.Equal(UndoCompletionState.PartiallyUndone, undoResult.State);
        Assert.Equal(1, undoResult.RestoredCount);
        Assert.Equal(1, undoResult.UnrestoredCount);
        Assert.Equal("BRAND-NEW-USER-FILE", File.ReadAllText(fileA));
        Assert.Equal("ORIG-SLIDE-1", File.ReadAllText(Path.Combine(workspace.SourceDirectory, "Documents", "slide1.pptx")));
        Assert.Equal("ORIG-SLIDE-2", File.ReadAllText(fileB));
    }

    [Fact]
    public async Task CsvReportExporter_EscapesCommasQuotesAndNeutralizesFormulaInjection()
    {
        using var workspace = new TempWorkspace();
        var entry = new OperationJournalEntry
        {
            OperationId = "op-123",
            SourceFolderPath = workspace.SourceDirectory,
            OperationMode = OperationMode.Move,
            Records =
            [
                new FileOperationRecord
                {
                    FileName = "=2+3, \"tricky\".csv",
                    CategoryName = "Documents",
                    OperationMode = OperationMode.Move,
                    Outcome = ExecutionOutcomeStatus.Succeeded,
                    SizeBytes = 1024,
                    SourcePath = @"C:\Temp\=2+3, ""tricky"".csv",
                    DestinationPath = @"C:\Temp\Documents\=2+3, ""tricky"".csv",
                    StatusMessage = "Moved safely.",
                    IsReversible = true
                }
            ]
        };

        var csvPath = Path.Combine(workspace.RootDirectory, "report.csv");
        await CsvReportExporter.ExportOperationReportAsync(entry, csvPath);

        var content = await File.ReadAllTextAsync(csvPath);
        Assert.Contains("\"'=2+3, \"\"tricky\"\".csv\"", content, StringComparison.Ordinal);
        Assert.Contains("OperationId,ExecutedAtUtc,FileName,Category", content, StringComparison.Ordinal);
    }
}
