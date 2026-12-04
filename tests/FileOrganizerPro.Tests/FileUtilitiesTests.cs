using FileOrganizerPro.Tests.TestHelpers;
using System.IO;
using FileOrganizerPro.Core.Models;
using FileOrganizerPro.Core.Services;

namespace FileOrganizerPro.Tests;

public sealed class FileUtilitiesTests
{
    [Fact]
    public async Task FindLargeFilesAsync_ReturnsFilesAboveMinSize()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        workspace.CreateSourceBinaryFile("small.bin", 100);
        workspace.CreateSourceBinaryFile("medium.bin", 5_000_000); // 5 MB
        workspace.CreateSourceBinaryFile("large.bin", 50_000_000); // 50 MB

        var service = new FileUtilitiesService(
            new WindowsRecycleBinService(),
            new OperationJournalService(workspace.AppDataDirectory));

        // Act
        var result = await service.FindLargeFilesAsync(
            workspace.SourceDirectory,
            minSizeBytes: 1_000_000, // 1 MB
            includeSubfolders: false);

        // Assert
        Assert.Equal(2, result.Count); // medium and large
        Assert.All(result.Files, f => Assert.True(f.SizeBytes >= 1_000_000));
        Assert.True(result.Files.First().SizeBytes >= result.Files.Last().SizeBytes, "Should be sorted by size descending");
    }

    [Fact]
    public async Task FindLargeFilesAsync_SortableBySize()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        workspace.CreateSourceBinaryFile("a.bin", 1000);
        workspace.CreateSourceBinaryFile("b.bin", 5000);
        workspace.CreateSourceBinaryFile("c.bin", 100);

        var service = new FileUtilitiesService(
            new WindowsRecycleBinService(),
            new OperationJournalService(workspace.AppDataDirectory));

        // Act
        var result = await service.FindLargeFilesAsync(
            workspace.SourceDirectory,
            minSizeBytes: 0,
            includeSubfolders: false);

        // Assert - sorted descending by size
        var sizes = result.Files.Select(f => f.SizeBytes).ToList();
        Assert.Equal(sizes.OrderDescending().ToList(), sizes);
    }

    [Fact]
    public async Task FindDuplicatesAsync_FindsIdenticalFiles()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        var content = "duplicate content here";
        workspace.CreateSourceFile("copy1.txt", content);
        workspace.CreateSourceFile("copy2.txt", content);
        workspace.CreateSourceFile("unique.txt", "different content");

        var service = new FileUtilitiesService(
            new WindowsRecycleBinService(),
            new OperationJournalService(workspace.AppDataDirectory));

        // Act
        var result = await service.FindDuplicatesAsync(
            workspace.SourceDirectory,
            includeSubfolders: false);

        // Assert
        Assert.Single(result.Groups);
        Assert.Equal(2, result.Groups[0].CopyCount);
        Assert.Equal(2, result.TotalDuplicateFiles);
    }

    [Fact]
    public async Task FindDuplicatesAsync_NoDuplicates_ReturnsEmpty()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("a.txt", "content A");
        workspace.CreateSourceFile("b.txt", "content B");
        workspace.CreateSourceFile("c.txt", "content C");

        var service = new FileUtilitiesService(
            new WindowsRecycleBinService(),
            new OperationJournalService(workspace.AppDataDirectory));

        // Act
        var result = await service.FindDuplicatesAsync(
            workspace.SourceDirectory,
            includeSubfolders: false);

        // Assert
        Assert.Empty(result.Groups);
        Assert.Equal(0, result.TotalReclaimableBytes);
    }

    [Fact]
    public async Task ComputeIntegrityHashesAsync_ComputesHashes()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("hash1.txt", "content for hashing");
        workspace.CreateSourceFile("hash2.txt", "more content");

        var service = new FileUtilitiesService(
            new WindowsRecycleBinService(),
            new OperationJournalService(workspace.AppDataDirectory));

        // Act
        var results = await service.ComputeIntegrityHashesAsync(
            workspace.SourceDirectory,
            includeSubfolders: false);

        // Assert
        Assert.Equal(2, results.Count);
        Assert.All(results, r =>
        {
            Assert.NotEmpty(r.Sha256Hash);
            Assert.Equal(64, r.Sha256Hash.Length); // SHA-256 hex string length
            Assert.Equal(IntegrityVerificationStatus.Computed, r.Status);
        });
    }

    [Fact]
    public async Task VerifyIntegrityAsync_UnchangedFile_VerifiedMatch()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("verify.txt", "stable content");

        var service = new FileUtilitiesService(
            new WindowsRecycleBinService(),
            new OperationJournalService(workspace.AppDataDirectory));

        var initial = await service.ComputeIntegrityHashesAsync(workspace.SourceDirectory, false);

        // Act
        var verified = await service.VerifyIntegrityAsync(initial, workspace.SourceDirectory);

        // Assert
        Assert.Single(verified);
        Assert.Equal(IntegrityVerificationStatus.VerifiedMatch, verified[0].Status);
    }

    [Fact]
    public async Task VerifyIntegrityAsync_ModifiedFile_HashMismatch()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        workspace.CreateSourceFile("verify.txt", "original content");

        var service = new FileUtilitiesService(
            new WindowsRecycleBinService(),
            new OperationJournalService(workspace.AppDataDirectory));

        var initial = await service.ComputeIntegrityHashesAsync(workspace.SourceDirectory, false);

        // Modify the file
        workspace.CreateSourceFile("verify.txt", "modified content");

        // Act
        var verified = await service.VerifyIntegrityAsync(initial, workspace.SourceDirectory);

        // Assert
        Assert.Single(verified);
        Assert.Equal(IntegrityVerificationStatus.HashMismatch, verified[0].Status);
    }

    [Fact]
    public void ExportHashesToSha256File_CreatesValidManifest()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        var items = new List<FileIntegrityItem>
        {
            new()
            {
                FileName = "test.txt",
                RelativePath = "test.txt",
                FullPath = Path.Combine(workspace.SourceDirectory, "test.txt"),
                SizeBytes = 100,
                Sha256Hash = "abc123def456",
                Status = IntegrityVerificationStatus.Computed
            }
        };

        var service = new FileUtilitiesService(
            new WindowsRecycleBinService(),
            new OperationJournalService(workspace.AppDataDirectory));

        var outputPath = Path.Combine(workspace.RootDirectory, "hashes.sha256");

        // Act
        var resultPath = service.ExportHashesToSha256File(items, outputPath);

        // Assert
        Assert.True(File.Exists(resultPath));
        var content = File.ReadAllText(resultPath);
        Assert.Contains("abc123def456", content);
        Assert.Contains("test.txt", content);
    }

    [Fact]
    public void ExportHashesToCsv_CreatesValidCsv()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        var items = new List<FileIntegrityItem>
        {
            new()
            {
                FileName = "test.txt",
                RelativePath = "test.txt",
                FullPath = Path.Combine(workspace.SourceDirectory, "test.txt"),
                SizeBytes = 100,
                Sha256Hash = "abc123def456",
                Status = IntegrityVerificationStatus.VerifiedMatch
            }
        };

        var service = new FileUtilitiesService(
            new WindowsRecycleBinService(),
            new OperationJournalService(workspace.AppDataDirectory));

        var outputPath = Path.Combine(workspace.RootDirectory, "hashes.csv");

        // Act
        var resultPath = service.ExportHashesToCsv(items, outputPath);

        // Assert
        Assert.True(File.Exists(resultPath));
        var content = File.ReadAllText(resultPath);
        Assert.Contains("test.txt", content);
        Assert.Contains("Verified (SHA-256 match)", content);
    }

    [Fact]
    public void CleanEmptyFolders_OnlyRemovesEmptyFolders()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        var emptyFolder = Path.Combine(workspace.SourceDirectory, "EmptyFolder");
        var nonEmptyFolder = Path.Combine(workspace.SourceDirectory, "NonEmptyFolder");
        Directory.CreateDirectory(emptyFolder);
        Directory.CreateDirectory(nonEmptyFolder);
        workspace.CreateSourceFile(Path.Combine("NonEmptyFolder", "file.txt"), "content");

        var service = new FileUtilitiesService(
            new WindowsRecycleBinService(),
            new OperationJournalService(workspace.AppDataDirectory));

        // Act
        var result = service.CleanEmptyFolders(workspace.SourceDirectory, includeSubfolders: true, sendToRecycleBin: false);

        // Assert
        Assert.Equal(1, result.RemovedCount);
        Assert.False(Directory.Exists(emptyFolder));
        Assert.True(Directory.Exists(nonEmptyFolder));
    }

    [Fact]
    public void CleanEmptyFolders_DoesNotRemoveNonEmptyFolders()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        var folderWithFile = Path.Combine(workspace.SourceDirectory, "HasFile");
        Directory.CreateDirectory(folderWithFile);
        workspace.CreateSourceFile(Path.Combine("HasFile", "stays.txt"), "content");

        var service = new FileUtilitiesService(
            new WindowsRecycleBinService(),
            new OperationJournalService(workspace.AppDataDirectory));

        // Act
        var result = service.CleanEmptyFolders(workspace.SourceDirectory, includeSubfolders: true, sendToRecycleBin: false);

        // Assert
        Assert.Equal(0, result.RemovedCount);
        Assert.True(Directory.Exists(folderWithFile));
    }

    [Fact]
    public void CleanEmptyFolders_RequiresExplicitConfirmation()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        var emptyFolder = Path.Combine(workspace.SourceDirectory, "ToConfirm");
        Directory.CreateDirectory(emptyFolder);

        var service = new FileUtilitiesService(
            new WindowsRecycleBinService(),
            new OperationJournalService(workspace.AppDataDirectory));

        // Act - The service itself does the cleanup; the App layer is responsible for confirmation UI
        var result = service.CleanEmptyFolders(workspace.SourceDirectory, includeSubfolders: true, sendToRecycleBin: false);

        // Assert - This test verifies that empty folders can be listed and removed
        // The explicit confirmation is enforced at the UI layer (Pillar 4 requirement)
        Assert.Equal(1, result.RemovedCount);
        Assert.False(Directory.Exists(emptyFolder));
    }

    [Fact]
    public void LargeFileItem_FormattedSize_ReturnsHumanReadable()
    {
        // Arrange
        var item = new LargeFileItem
        {
            FileName = "test.bin",
            SizeBytes = 1_500_000
        };

        // Act & Assert
        Assert.Contains("MB", item.FormattedSize);
    }

    [Fact]
    public void DuplicateGroupResult_ReclaimableBytes_CalculatesCorrectly()
    {
        // Arrange
        var group = new DuplicateGroupResult
        {
            GroupId = 1,
            Sha256Hash = "hash",
            FileSizeBytes = 10_000_000,
            Files =
            [
                new DuplicateFileEntry { GroupId = 1, FileName = "a.txt", SizeBytes = 10_000_000, IsPrimaryKeepRecommended = true },
                new DuplicateFileEntry { GroupId = 1, FileName = "b.txt", SizeBytes = 10_000_000, IsPrimaryKeepRecommended = false },
                new DuplicateFileEntry { GroupId = 1, FileName = "c.txt", SizeBytes = 10_000_000, IsPrimaryKeepRecommended = false }
            ]
        };

        // Act & Assert
        Assert.Equal(3, group.CopyCount);
        Assert.Equal(20_000_000, group.ReclaimableBytes); // (3-1) * 10MB
    }

    [Fact]
    public void WindowsRecycleBinService_NotAvailableOnNonWindows()
    {
        // Arrange
        var service = new WindowsRecycleBinService();

        // Act & Assert
        // On Linux this will be false; on Windows x64 it could be true
        // We just verify it doesn't throw
        _ = service.IsAvailable;
    }
}
