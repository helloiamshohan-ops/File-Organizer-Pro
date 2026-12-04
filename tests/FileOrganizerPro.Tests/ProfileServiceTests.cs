using FileOrganizerPro.Tests.TestHelpers;
using System.IO;
using FileOrganizerPro.Core.Models;
using FileOrganizerPro.Core.Services;

namespace FileOrganizerPro.Tests;

public sealed class ProfileServiceTests
{
    [Fact]
    public void ExportProfile_ValidProfile_CreatesValidJsonFile()
    {
        // Arrange
        var service = new ProfileService();
        var profile = new OrganizationProfile
        {
            Id = "profile-export-1",
            Name = "Export Test",
            Description = "Testing export",
            IsPinned = true,
            SourceFolderPath = "C:\\Test",
            OperationMode = OperationMode.Move,
            CollisionPolicy = CollisionPolicy.Rename,
            Rules =
            [
                new AdvancedOrganizationRule
                {
                    Id = "rule-1",
                    Name = "Images",
                    Priority = 10,
                    IsEnabled = true,
                    Extensions = [".jpg"],
                    CategoryName = "Images",
                    DestinationFolderName = "Images"
                }
            ]
        };

        var exportPath = Path.Combine(Path.GetTempPath(), "fop_export_test.fopprofile.json");

        try
        {
            // Act
            var result = service.ExportProfile(profile, exportPath);

            // Assert
            Assert.True(result.IsValid);
            Assert.Equal(exportPath, result.FilePath);
            Assert.True(File.Exists(exportPath));

            var json = File.ReadAllText(exportPath);
            Assert.Contains("Export Test", json);
            Assert.Contains("schemaVersion", json);
        }
        finally
        {
            if (File.Exists(exportPath))
                File.Delete(exportPath);
        }
    }

    [Fact]
    public async Task ImportProfile_ValidExportedProfile_ImportsSuccessfully()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        var service = new ProfileService();
        var profile = new OrganizationProfile
        {
            Id = "profile-import-1",
            Name = "Import Test",
            Description = "Testing import",
            SourceFolderPath = workspace.SourceDirectory,
            OperationMode = OperationMode.Copy,
            CollisionPolicy = CollisionPolicy.Skip,
            Rules =
            [
                new AdvancedOrganizationRule
                {
                    Id = "rule-import-1",
                    Name = "Import Images",
                    Priority = 10,
                    IsEnabled = true,
                    Extensions = [".jpg"],
                    CategoryName = "Images",
                    DestinationFolderName = "Images"
                }
            ]
        };

        var exportPath = Path.Combine(Path.GetTempPath(), "fop_import_test.fopprofile.json");

        try
        {
            var exportResult = service.ExportProfile(profile, exportPath);
            Assert.True(exportResult.IsValid);

            // Act
            var importResult = service.ImportProfile(exportPath);

            // Assert
            Assert.True(importResult.IsValid);
            Assert.NotNull(importResult.Profile);
            Assert.Equal("Import Test", importResult.Profile!.Name);
            Assert.False(importResult.Profile.AutoOrganizeInWatchMode, "Imported profiles must not auto-organize");
            Assert.Single(importResult.Profile.Rules);
        }
        finally
        {
            if (File.Exists(exportPath))
                File.Delete(exportPath);
        }
    }

    [Fact]
    public void ImportProfile_FileWithExecutableContent_IsRejected()
    {
        // Arrange
        var service = new ProfileService();
        var maliciousPath = Path.Combine(Path.GetTempPath(), "malicious.fopprofile.json");

        try
        {
            File.WriteAllText(maliciousPath, """
                {
                  "profile": {
                    "name": "Malicious",
                    "script": "<script>alert('xss')</script>"
                  }
                }
                """);

            // Act
            var result = service.ImportProfile(maliciousPath);

            // Assert
            Assert.False(result.IsValid);
            Assert.Contains("executable", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (File.Exists(maliciousPath))
                File.Delete(maliciousPath);
        }
    }

    [Fact]
    public void ImportProfile_NonexistentFile_IsRejected()
    {
        // Arrange
        var service = new ProfileService();

        // Act
        var result = service.ImportProfile(Path.Combine(Path.GetTempPath(), "nonexistent.fopprofile.json"));

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains("not found", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ImportProfile_FileTooLarge_IsRejected()
    {
        // Arrange
        var service = new ProfileService();
        var largePath = Path.Combine(Path.GetTempPath(), "large.fopprofile.json");

        try
        {
            // Create a file larger than 2 MB
            var largeContent = new string('x', 3_000_000);
            File.WriteAllText(largePath, $"{{\"profile\": {{\"name\": \"Large\", \"data\": \"{largeContent}\"}}}}");

            // Act
            var result = service.ImportProfile(largePath);

            // Assert
            Assert.False(result.IsValid);
            Assert.Contains("too large", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (File.Exists(largePath))
                File.Delete(largePath);
        }
    }

    [Fact]
    public void ImportProfile_InvalidJson_IsRejected()
    {
        // Arrange
        var service = new ProfileService();
        var invalidPath = Path.Combine(Path.GetTempPath(), "invalid.fopprofile.json");

        try
        {
            File.WriteAllText(invalidPath, "{ not valid json }");

            // Act
            var result = service.ImportProfile(invalidPath);

            // Assert
            Assert.False(result.IsValid);
            Assert.Contains("JSON", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (File.Exists(invalidPath))
                File.Delete(invalidPath);
        }
    }

    [Fact]
    public void ValidateProfile_ReplacePolicyWithMoveOrCopy_ReturnsError()
    {
        // Arrange
        var service = new ProfileService();
        var profile = new OrganizationProfile
        {
            Name = "Replace Profile",
            SourceFolderPath = "C:\\Test",
            OperationMode = OperationMode.Move,
            CollisionPolicy = CollisionPolicy.Replace,
            Rules =
            [
                new AdvancedOrganizationRule
                {
                    Id = "r1",
                    Name = "Test",
                    Priority = 10,
                    IsEnabled = true,
                    Extensions = [".txt"],
                    CategoryName = "Test",
                    DestinationFolderName = "Test"
                }
            ]
        };

        // Act
        var isValid = service.ValidateProfile(profile, out var errors);

        // Assert
        Assert.False(isValid);
        Assert.Contains(errors, e => e.Contains("Replace", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ValidateProfile_ValidProfile_Passes()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        var service = new ProfileService();
        var profile = new OrganizationProfile
        {
            Name = "Valid Profile",
            SourceFolderPath = workspace.SourceDirectory,
            OperationMode = OperationMode.Move,
            CollisionPolicy = CollisionPolicy.Rename,
            Rules =
            [
                new AdvancedOrganizationRule
                {
                    Id = "r1",
                    Name = "Test",
                    Priority = 10,
                    IsEnabled = true,
                    Extensions = [".txt"],
                    CategoryName = "Test",
                    DestinationFolderName = "Test"
                }
            ]
        };

        // Act
        var isValid = service.ValidateProfile(profile, out var errors);

        // Assert
        Assert.True(isValid);
        Assert.Empty(errors);
    }
}
