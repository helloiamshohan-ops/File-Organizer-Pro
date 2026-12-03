using System.IO;
using FileOrganizerPro.Core.Models;
using FileOrganizerPro.Core.Services;
using FileOrganizerPro.Tests.TestHelpers;

namespace FileOrganizerPro.Tests;

public sealed class ExecutionCollisionAndPartialFailureTests
{
    [Fact]
    public async Task Execute_CopyMode_LeavesOriginalsIntactAndCreatesOrganizedCopies()
    {
        using var workspace = new TempWorkspace();
        var origPhoto = workspace.CreateSourceFile("sunset.jpg", "photo-data");
        var origSong = workspace.CreateSourceFile("track.mp3", "audio-data");

        var planner = new OrganizationPlanner();
        var journal = new OperationJournalService(workspace.AppDataDirectory);
        var executor = new OrganizationExecutor(journal);

        var plan = await planner.BuildPreviewPlanAsync(new ScanOptions
        {
            SourceFolderPath = workspace.SourceDirectory,
            OperationMode = OperationMode.Copy,
            CollisionPolicy = CollisionPolicy.Rename,
            CategoryRules = DefaultRulesProvider.CreateDefaultRules(),
            ProtectedAppDataPath = workspace.AppDataDirectory
        });

        var result = await executor.ExecuteAsync(new ExecutionRequest { Plan = plan });

        Assert.Equal(RunCompletionState.Completed, result.CompletionState);
        Assert.Equal(2, result.SucceededCount);
        Assert.True(File.Exists(origPhoto));
        Assert.True(File.Exists(origSong));
        Assert.True(File.Exists(Path.Combine(workspace.SourceDirectory, "Images", "sunset.jpg")));
        Assert.True(File.Exists(Path.Combine(workspace.SourceDirectory, "Music", "track.mp3")));
    }

    [Fact]
    public async Task Execute_CollisionRenameAndSkip_NeverOverwriteExistingDestinationFile()
    {
        using var workspace = new TempWorkspace();
        var existingDest = workspace.CreateSourceFile(Path.Combine("Documents", "notes.txt"), "EXISTING-KEEP");
        var incoming = workspace.CreateSourceFile("notes.txt", "INCOMING-NEW");

        var planner = new OrganizationPlanner();
        var journal = new OperationJournalService(workspace.AppDataDirectory);
        var executor = new OrganizationExecutor(journal);

        // 1. Test Skip policy
        var skipPlan = await planner.BuildPreviewPlanAsync(new ScanOptions
        {
            SourceFolderPath = workspace.SourceDirectory,
            OperationMode = OperationMode.Move,
            CollisionPolicy = CollisionPolicy.Skip,
            CategoryRules = DefaultRulesProvider.CreateDefaultRules(),
            ProtectedAppDataPath = workspace.AppDataDirectory
        });

        var skipEntry = await executor.ExecuteAsync(new ExecutionRequest { Plan = skipPlan });
        Assert.Equal(0, skipEntry.SucceededCount);
        Assert.Equal(1, skipEntry.SkippedCount);
        Assert.Equal("EXISTING-KEEP", File.ReadAllText(existingDest));
        Assert.Equal("INCOMING-NEW", File.ReadAllText(incoming));

        // 2. Test Rename policy
        var renamePlan = await planner.BuildPreviewPlanAsync(new ScanOptions
        {
            SourceFolderPath = workspace.SourceDirectory,
            OperationMode = OperationMode.Move,
            CollisionPolicy = CollisionPolicy.Rename,
            CategoryRules = DefaultRulesProvider.CreateDefaultRules(),
            ProtectedAppDataPath = workspace.AppDataDirectory
        });

        var renameEntry = await executor.ExecuteAsync(new ExecutionRequest { Plan = renamePlan });
        Assert.Equal(RunCompletionState.Completed, renameEntry.CompletionState);
        Assert.Equal("EXISTING-KEEP", File.ReadAllText(existingDest));
        Assert.Equal("INCOMING-NEW", File.ReadAllText(Path.Combine(workspace.SourceDirectory, "Documents", "notes (1).txt")));
        Assert.False(File.Exists(incoming));
    }

    [Fact]
    public async Task Execute_ReplacePolicy_RequiresExplicitConfirmationAndMarksIrreversible()
    {
        using var workspace = new TempWorkspace();
        var existingDest = workspace.CreateSourceFile(Path.Combine("Documents", "contract.pdf"), "OLD-VERSION");
        workspace.CreateSourceFile("contract.pdf", "NEW-VERSION");

        var planner = new OrganizationPlanner();
        var journal = new OperationJournalService(workspace.AppDataDirectory);
        var executor = new OrganizationExecutor(journal);

        var replacePlan = await planner.BuildPreviewPlanAsync(new ScanOptions
        {
            SourceFolderPath = workspace.SourceDirectory,
            OperationMode = OperationMode.Move,
            CollisionPolicy = CollisionPolicy.Replace,
            CategoryRules = DefaultRulesProvider.CreateDefaultRules(),
            ProtectedAppDataPath = workspace.AppDataDirectory
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            executor.ExecuteAsync(new ExecutionRequest
            {
                Plan = replacePlan,
                ExplicitReplaceConfirmationGranted = false
            }));

        Assert.Equal("OLD-VERSION", File.ReadAllText(existingDest));

        var confirmedEntry = await executor.ExecuteAsync(new ExecutionRequest
        {
            Plan = replacePlan,
            ExplicitReplaceConfirmationGranted = true
        });

        Assert.Equal(RunCompletionState.Completed, confirmedEntry.CompletionState);
        Assert.Equal("NEW-VERSION", File.ReadAllText(existingDest));

        var record = Assert.Single(confirmedEntry.Records);
        Assert.True(record.OverwroteExistingFile);
        Assert.False(record.IsReversible);
    }

    [Fact]
    public async Task Execute_WhenOneFileLocked_ReportsPartiallyCompletedAndActionableGuidance()
    {
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("unlocked1.jpg", "ok-1");
        var lockedPath = workspace.CreateSourceFile("locked_in_editor.pdf", "busy");
        workspace.CreateSourceFile("unlocked2.zip", "ok-2");

        var planner = new OrganizationPlanner();
        var journal = new OperationJournalService(workspace.AppDataDirectory);
        var executor = new OrganizationExecutor(journal);

        var plan = await planner.BuildPreviewPlanAsync(new ScanOptions
        {
            SourceFolderPath = workspace.SourceDirectory,
            OperationMode = OperationMode.Move,
            CollisionPolicy = CollisionPolicy.Rename,
            CategoryRules = DefaultRulesProvider.CreateDefaultRules(),
            ProtectedAppDataPath = workspace.AppDataDirectory
        });

        OperationJournalEntry entry;
        await using (var exclusiveLock = new FileStream(lockedPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            entry = await executor.ExecuteAsync(new ExecutionRequest { Plan = plan });
        }

        Assert.Equal(RunCompletionState.PartiallyCompleted, entry.CompletionState);
        Assert.Equal(2, entry.SucceededCount);
        Assert.Equal(1, entry.FailedCount);
        Assert.True(File.Exists(lockedPath));

        var failedRecord = Assert.Single(entry.Records, r => r.Outcome == ExecutionOutcomeStatus.Failed);
        Assert.False(string.IsNullOrWhiteSpace(failedRecord.ErrorCode));
        Assert.False(string.IsNullOrWhiteSpace(failedRecord.RecoveryGuidance));
    }

    [Fact]
    public async Task JournalService_WhenInterruptedInProgress_NeverFalselyReportsCompletedOnReload()
    {
        using var workspace = new TempWorkspace();
        var journal = new OperationJournalService(workspace.AppDataDirectory);

        var crashedEntry = new OperationJournalEntry
        {
            SourceFolderPath = workspace.SourceDirectory,
            OperationMode = OperationMode.Move,
            CollisionPolicy = CollisionPolicy.Rename,
            CompletionState = RunCompletionState.InProgress,
            SummaryMessage = "Running...",
            Records =
            [
                new FileOperationRecord
                {
                    FileName = "done.jpg",
                    Outcome = ExecutionOutcomeStatus.Succeeded,
                    IsReversible = true
                }
            ]
        };

        await journal.SaveOrUpdateEntryAsync(crashedEntry);

        var reloaded = await journal.GetLatestEntryAsync();

        Assert.NotNull(reloaded);
        Assert.Equal(RunCompletionState.PartiallyCompleted, reloaded.CompletionState);
        Assert.NotEqual(RunCompletionState.Completed, reloaded.CompletionState);
    }
}
