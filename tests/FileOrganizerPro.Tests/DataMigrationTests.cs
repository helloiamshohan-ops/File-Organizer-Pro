using FileOrganizerPro.Tests.TestHelpers;
using System.IO;
using FileOrganizerPro.Core.Models;
using FileOrganizerPro.Core.Services;

namespace FileOrganizerPro.Tests;

public sealed class DataMigrationTests
{
    [Fact]
    public void DeserializeAndMigrateSettings_V1SettingsNoSchemaVersion_UpgradesToV2()
    {
        // Arrange: V1 settings.json has no schemaVersion property
        var v1Json = """
            {
              "theme": "Light",
              "defaultOperationMode": "Move",
              "defaultCollisionPolicy": "Rename",
              "includeSubfoldersByDefault": false,
              "detectDuplicatesByDefault": false,
              "organizeUnmatchedToOther": true,
              "skipHiddenAndSystemFiles": true,
              "recentFolders": ["C:\\Users\\Test\\Downloads"],
              "pinnedFolders": [],
              "categoryRules": [
                {
                  "id": "cat-images",
                  "categoryName": "Images",
                  "destinationFolderName": "Images",
                  "badgeKey": "Images",
                  "isEnabled": true,
                  "isFallbackOther": false,
                  "extensions": [".jpg", ".png"]
                },
                {
                  "id": "cat-other",
                  "categoryName": "Other",
                  "destinationFolderName": "Other",
                  "badgeKey": "Other",
                  "isEnabled": true,
                  "isFallbackOther": true,
                  "extensions": []
                }
              ]
            }
            """;

        // Act
        var (settings, wasMigrated) = DataMigrationService.DeserializeAndMigrateSettings(v1Json);

        // Assert
        Assert.True(wasMigrated, "V1 settings without schemaVersion should be migrated");
        Assert.Equal(DataMigrationService.CurrentSchemaVersion, settings.SchemaVersion);
        Assert.NotEmpty(settings.AdvancedRules);
        Assert.NotEmpty(settings.Profiles);
        Assert.Equal(AppTheme.Light, settings.Theme);
        Assert.Equal(OperationMode.Move, settings.DefaultOperationMode);
        Assert.Single(settings.RecentFolders);
    }

    [Fact]
    public void DeserializeAndMigrateSettings_V2Settings_MigratesToV3()
    {
        // Arrange: V2 settings have schemaVersion 2 and V2 categories (no Design, Fonts, Email, VirtualMachines)
        var v2Json = """
            {
              "schemaVersion": 2,
              "theme": "Dark",
              "defaultOperationMode": "Copy",
              "defaultCollisionPolicy": "Skip",
              "includeSubfoldersByDefault": true,
              "detectDuplicatesByDefault": true,
              "organizeUnmatchedToOther": false,
              "skipHiddenAndSystemFiles": true,
              "recentFolders": [],
              "pinnedFolders": [],
              "categoryRules": [
                {
                  "id": "cat-images",
                  "categoryName": "Images",
                  "destinationFolderName": "Images",
                  "badgeKey": "Images",
                  "isEnabled": true,
                  "isFallbackOther": false,
                  "extensions": [".jpg", ".png"]
                },
                {
                  "id": "cat-other",
                  "categoryName": "Other",
                  "destinationFolderName": "Other",
                  "badgeKey": "Other",
                  "isEnabled": true,
                  "isFallbackOther": true,
                  "extensions": []
                }
              ],
              "advancedRules": [
                {
                  "id": "adv-1",
                  "name": "Images Rule",
                  "priority": 10,
                  "isEnabled": true,
                  "isFallbackRule": false,
                  "extensions": [".jpg", ".png"],
                  "categoryName": "Images",
                  "destinationFolderName": "Images",
                  "badgeKey": "Images"
                }
              ],
              "profiles": [
                {
                  "id": "profile-1",
                  "name": "Test Profile",
                  "description": "A test profile",
                  "isPinned": true,
                  "sourceFolderPath": "C:\\Test",
                  "operationMode": "Move",
                  "collisionPolicy": "Rename",
                  "includeSubfolders": false,
                  "detectDuplicates": false,
                  "organizeUnmatchedToOther": true,
                  "skipHiddenAndSystemFiles": true,
                  "autoOrganizeInWatchMode": false,
                  "rules": []
                }
              ]
            }
            """;

        // Act
        var (settings, wasMigrated) = DataMigrationService.DeserializeAndMigrateSettings(v2Json);

        // Assert
        Assert.True(wasMigrated, "V2 settings should be migrated to V3");
        Assert.Equal(DataMigrationService.CurrentSchemaVersion, settings.SchemaVersion);
        Assert.Equal(3, settings.SchemaVersion);
        Assert.Equal(AppTheme.Dark, settings.Theme);
        // V3 default rules should be present (new categories added)
        var categoryNames = settings.CategoryRules.Select(c => c.CategoryName).ToHashSet();
        Assert.Contains("Design & Creative", categoryNames);
        Assert.Contains("Fonts", categoryNames);
        Assert.Contains("Email & Contacts", categoryNames);
        Assert.Contains("Virtual Machines", categoryNames);
        // Existing V2 categories preserved
        Assert.Contains("Images", categoryNames);
        Assert.Contains("Other", categoryNames);
        // Profiles regenerated with V3 defaults
        Assert.NotEmpty(settings.Profiles);
        Assert.Contains("Design & Creative", settings.Profiles.SelectMany(p => p.Rules).Select(r => r.CategoryName));
    }

    [Fact]
    public void DeserializeAndMigrateSettings_V3SettingsAlreadyCurrent_NoMigrationNeeded()
    {
        // Arrange: V3 settings already have schemaVersion 3 with valid rules and profiles
        var v3Json = """
            {
              "schemaVersion": 3,
              "theme": "Light",
              "defaultOperationMode": "Move",
              "defaultCollisionPolicy": "Rename",
              "includeSubfoldersByDefault": false,
              "detectDuplicatesByDefault": false,
              "organizeUnmatchedToOther": true,
              "skipHiddenAndSystemFiles": true,
              "recentFolders": [],
              "pinnedFolders": [],
              "categoryRules": [
                {
                  "id": "cat-images",
                  "categoryName": "Images",
                  "destinationFolderName": "Images",
                  "badgeKey": "Images",
                  "isEnabled": true,
                  "isFallbackOther": false,
                  "extensions": [".jpg", ".png"]
                },
                {
                  "id": "cat-other",
                  "categoryName": "Other",
                  "destinationFolderName": "Other",
                  "badgeKey": "Other",
                  "isEnabled": true,
                  "isFallbackOther": true,
                  "extensions": []
                }
              ],
              "advancedRules": [
                {
                  "id": "adv-1",
                  "name": "Images Rule",
                  "priority": 10,
                  "isEnabled": true,
                  "isFallbackRule": false,
                  "extensions": [".jpg", ".png"],
                  "categoryName": "Images",
                  "destinationFolderName": "Images",
                  "badgeKey": "Images"
                }
              ],
              "profiles": [
                {
                  "id": "profile-1",
                  "name": "Test Profile",
                  "description": "A test profile",
                  "isPinned": true,
                  "sourceFolderPath": "C:\\Test",
                  "operationMode": "Move",
                  "collisionPolicy": "Rename",
                  "includeSubfolders": false,
                  "detectDuplicates": false,
                  "organizeUnmatchedToOther": true,
                  "skipHiddenAndSystemFiles": true,
                  "autoOrganizeInWatchMode": false,
                  "rules": []
                }
              ]
            }
            """;

        // Act
        var (settings, wasMigrated) = DataMigrationService.DeserializeAndMigrateSettings(v3Json);

        // Assert
        Assert.False(wasMigrated, "V3 settings should not need migration");
        Assert.Equal(DataMigrationService.CurrentSchemaVersion, settings.SchemaVersion);
        Assert.Equal(3, settings.SchemaVersion);
    }

    [Fact]
    public void DeserializeAndMigrateSettings_EmptyJson_ReturnsDefaults()
    {
        // Act
        var (settings, wasMigrated) = DataMigrationService.DeserializeAndMigrateSettings("");

        // Assert
        Assert.False(wasMigrated);
        Assert.Equal(DataMigrationService.CurrentSchemaVersion, settings.SchemaVersion);
        Assert.NotEmpty(settings.CategoryRules);
        Assert.NotEmpty(settings.AdvancedRules);
        Assert.NotEmpty(settings.Profiles);
    }

    [Fact]
    public void MigrateJournalDocumentInPlace_V1Journal_BackfillsActivityEvents()
    {
        // Arrange: V1 journal with schemaVersion 1
        var doc = new OperationJournalDocument
        {
            SchemaVersion = 1,
            Entries =
            [
                new OperationJournalEntry
                {
                    OperationId = "op-001",
                    OperationKind = "Organize",
                    StartedAtUtc = DateTime.UtcNow.AddDays(-2),
                    CompletedAtUtc = DateTime.UtcNow.AddDays(-1),
                    SourceFolderPath = "C:\\Users\\Test\\Downloads",
                    OperationMode = OperationMode.Move,
                    CompletionState = RunCompletionState.Completed,
                    SummaryMessage = "Successfully organized all 5 files.",
                },
                new OperationJournalEntry
                {
                    OperationId = "op-002",
                    OperationKind = "Organize",
                    StartedAtUtc = DateTime.UtcNow.AddDays(-1),
                    CompletedAtUtc = DateTime.UtcNow.AddHours(-2),
                    SourceFolderPath = "C:\\Users\\Test\\Documents",
                    OperationMode = OperationMode.Move,
                    CompletionState = RunCompletionState.PartiallyCompleted,
                    SummaryMessage = "Partially completed: 3 succeeded, 1 failed.",
                    WasUndone = true,
                    UndoneAtUtc = DateTime.UtcNow.AddHours(-1),
                    UndoSummary = "Restored moved files from previous run."
                }
            ]
        };

        // Act
        var changed = DataMigrationService.MigrateJournalDocumentInPlace(doc);

        // Assert
        Assert.True(changed);
        Assert.Equal(DataMigrationService.CurrentSchemaVersion, doc.SchemaVersion);
        // 2 entries create activity events, and 1 undo creates another = 3 activity events
        Assert.True(doc.ActivityEvents.Count >= 3, $"Expected at least 3 activity events, got {doc.ActivityEvents.Count}");
    }

    [Fact]
    public void MigrateJournalDocumentInPlace_V2Journal_MigratesToV3()
    {
        // Arrange: V2 journal with schemaVersion 2
        var doc = new OperationJournalDocument
        {
            SchemaVersion = 2,
            Entries =
            [
                new OperationJournalEntry
                {
                    OperationId = "op-001",
                    OperationKind = "Organize",
                    StartedAtUtc = DateTime.UtcNow.AddDays(-2),
                    CompletedAtUtc = DateTime.UtcNow.AddDays(-1),
                    SourceFolderPath = "C:\\Users\\Test\\Downloads",
                    OperationMode = OperationMode.Move,
                    CompletionState = RunCompletionState.Completed,
                    SummaryMessage = "Successfully organized all 5 files.",
                }
            ],
            ActivityEvents = []
        };

        // Act
        var changed = DataMigrationService.MigrateJournalDocumentInPlace(doc);

        // Assert
        Assert.True(changed);
        Assert.Equal(DataMigrationService.CurrentSchemaVersion, doc.SchemaVersion);
        Assert.Equal(3, doc.SchemaVersion);
    }

    [Fact]
    public void MigrateJournalDocumentInPlace_V3Journal_NoChanges()
    {
        // Arrange: V3 journal already migrated
        var doc = new OperationJournalDocument
        {
            SchemaVersion = 3,
            Entries = [],
            ActivityEvents = []
        };

        // Act
        var changed = DataMigrationService.MigrateJournalDocumentInPlace(doc);

        // Assert
        Assert.False(changed);
        Assert.Equal(3, doc.SchemaVersion);
    }

    [Fact]
    public async Task SettingsService_LoadMissingSettingsFile_ReturnsDefaults()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        var service = new SettingsService(workspace.AppDataDirectory);

        // Act
        var settings = await service.LoadAsync();

        // Assert
        Assert.Equal(DataMigrationService.CurrentSchemaVersion, settings.SchemaVersion);
        Assert.NotEmpty(settings.CategoryRules);
        Assert.NotEmpty(settings.Profiles);
    }

    [Fact]
    public async Task SettingsService_SaveAndLoad_PreservesAdvancedRulesAndProfiles()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        var service = new SettingsService(workspace.AppDataDirectory);
        var settings = new AppSettings
        {
            SchemaVersion = 2,
            Theme = AppTheme.Dark,
            AdvancedRules =
            [
                new AdvancedOrganizationRule
                {
                    Id = "rule-1",
                    Name = "Test Rule",
                    Priority = 5,
                    IsEnabled = true,
                    Extensions = [".test"],
                    CategoryName = "Test",
                    DestinationFolderName = "TestFolder",
                    BadgeKey = "Test"
                }
            ],
            Profiles =
            [
                new OrganizationProfile
                {
                    Id = "profile-1",
                    Name = "My Profile",
                    IsPinned = true,
                    SourceFolderPath = workspace.SourceDirectory,
                    Rules =
                    [
                        new AdvancedOrganizationRule
                        {
                            Id = "rule-2",
                            Name = "Profile Rule",
                            Priority = 10,
                            IsEnabled = true,
                            Extensions = [".doc"],
                            CategoryName = "Docs",
                            DestinationFolderName = "Documents"
                        }
                    ]
                }
            ]
        };

        // Act
        await service.SaveAsync(settings);
        var loaded = await service.LoadAsync();

        // Assert
        Assert.Equal(AppTheme.Dark, loaded.Theme);
        Assert.Single(loaded.AdvancedRules);
        Assert.Equal("Test Rule", loaded.AdvancedRules[0].Name);
        Assert.Single(loaded.Profiles);
        Assert.Equal("My Profile", loaded.Profiles[0].Name);
        Assert.True(loaded.Profiles[0].IsPinned);
        Assert.Single(loaded.Profiles[0].Rules);
    }
}
