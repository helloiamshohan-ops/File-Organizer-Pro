using FileOrganizerPro.Tests.TestHelpers;
using System.IO;
using FileOrganizerPro.Core.Models;
using FileOrganizerPro.Core.Services;

namespace FileOrganizerPro.Tests;

public sealed class BatchOrganizationTests
{
    [Fact]
    public async Task BuildBatchPreview_ValidFolders_CreatesPlanForEach()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("file1.txt", "content");
        workspace.CreateSourceFile("file2.jpg", "content");

        var profile = new OrganizationProfile
        {
            Id = "batch-profile-1",
            Name = "Batch Test",
            SourceFolderPath = workspace.SourceDirectory,
            OperationMode = OperationMode.Move,
            CollisionPolicy = CollisionPolicy.Rename,
            Rules = DefaultRulesProvider.CreateDefaultAdvancedRules()
        };

        var planner = new OrganizationPlanner();
        var executor = new OrganizationExecutor(new OperationJournalService(workspace.AppDataDirectory));
        var service = new BatchOrganizationService(executor, planner);

        // Act
        var plan = await service.BuildBatchPreviewAsync(
            profile,
            [workspace.SourceDirectory],
            protectedAppDataPath: workspace.AppDataDirectory);

        // Assert
        Assert.Equal(1, plan.TotalJobsCount);
        Assert.False(plan.HasAnySafetyError);
        Assert.True(plan.CanStartBatch);
        Assert.True(plan.TotalActionableFiles > 0);
    }

    [Fact]
    public async Task BuildBatchPreview_InvalidFolder_HasSafetyError()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        var profile = new OrganizationProfile
        {
            Name = "Invalid Batch",
            SourceFolderPath = "C:\\Nonexistent\\Path",
            OperationMode = OperationMode.Move,
            CollisionPolicy = CollisionPolicy.Rename,
            Rules = DefaultRulesProvider.CreateDefaultAdvancedRules()
        };

        var planner = new OrganizationPlanner();
        var executor = new OrganizationExecutor(new OperationJournalService(workspace.AppDataDirectory));
        var service = new BatchOrganizationService(executor, planner);

        // Act
        var plan = await service.BuildBatchPreviewAsync(
            profile,
            ["C:\\Nonexistent\\Path"],
            protectedAppDataPath: workspace.AppDataDirectory);

        // Assert
        Assert.True(plan.HasAnySafetyError);
        Assert.False(plan.CanStartBatch);
        Assert.NotNull(plan.Jobs.First().SafetyErrorMessage);
    }

    [Fact]
    public async Task ExecuteBatch_ReplacePolicyWithoutConfirmation_Throws()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("batch_file.txt", "content");

        var profile = new OrganizationProfile
        {
            Name = "Replace Batch",
            SourceFolderPath = workspace.SourceDirectory,
            OperationMode = OperationMode.Move,
            CollisionPolicy = CollisionPolicy.Replace,
            Rules = DefaultRulesProvider.CreateDefaultAdvancedRules()
        };

        var planner = new OrganizationPlanner();
        var executor = new OrganizationExecutor(new OperationJournalService(workspace.AppDataDirectory));
        var service = new BatchOrganizationService(executor, planner);

        var plan = await service.BuildBatchPreviewAsync(
            profile,
            [workspace.SourceDirectory],
            protectedAppDataPath: workspace.AppDataDirectory);

        // Act & Assert
        Assert.True(plan.RequiresExplicitReplaceConfirmation);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await service.ExecuteBatchAsync(plan, explicitReplaceConfirmationGranted: false));

        Assert.Contains("confirmation", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExecuteBatch_WithConfirmation_RunsSuccessfully()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("exec_file.txt", "content");

        var profile = new OrganizationProfile
        {
            Name = "Exec Batch",
            SourceFolderPath = workspace.SourceDirectory,
            OperationMode = OperationMode.Move,
            CollisionPolicy = CollisionPolicy.Rename,
            Rules = DefaultRulesProvider.CreateDefaultAdvancedRules()
        };

        var planner = new OrganizationPlanner();
        var journalService = new OperationJournalService(workspace.AppDataDirectory);
        var executor = new OrganizationExecutor(journalService);
        var service = new BatchOrganizationService(executor, planner);

        var plan = await service.BuildBatchPreviewAsync(
            profile,
            [workspace.SourceDirectory],
            protectedAppDataPath: workspace.AppDataDirectory);

        // Act
        var summary = await service.ExecuteBatchAsync(
            plan,
            explicitReplaceConfirmationGranted: true);

        // Assert
        Assert.Equal(RunCompletionState.Completed, summary.OverallState);
        Assert.True(summary.TotalSucceeded > 0);
    }

    [Fact]
    public void BatchPreviewPlan_CanStartBatch_RequiresValidJobs()
    {
        // Arrange
        var plan = new BatchPreviewPlan
        {
            Profile = new OrganizationProfile { Name = "Empty" },
            Jobs = []
        };

        // Act & Assert
        Assert.False(plan.CanStartBatch);
        Assert.Equal(0, plan.TotalJobsCount);
    }

    [Fact]
    public void BatchPreviewPlan_SafetyErrorBlocksStart()
    {
        // Arrange
        var plan = new BatchPreviewPlan
        {
            Profile = new OrganizationProfile { Name = "Error Batch" },
            Jobs =
            [
                new BatchJobPlanItem
                {
                    FolderPath = "C:\\Bad",
                    ProfileName = "Error Batch",
                    SafetyErrorMessage = "Folder not found",
                    SafetyGuidance = "Choose another folder"
                }
            ]
        };

        // Act & Assert
        Assert.True(plan.HasAnySafetyError);
        Assert.False(plan.CanStartBatch);
    }
}
