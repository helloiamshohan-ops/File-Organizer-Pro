using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public sealed class ProfileExportResult
{
    public bool IsValid { get; init; }
    public string? FilePath { get; init; }
    public string? ErrorMessage { get; init; }
    public string? Guidance { get; init; }
}

public sealed class ProfileImportResult
{
    public bool IsValid { get; init; }
    public OrganizationProfile? Profile { get; init; }
    public string? ErrorMessage { get; init; }
    public string? Guidance { get; init; }
}

public sealed class ProfileService
{
    private const int MaxProfileBytes = 2_000_000; // 2 MB safety cap

    private static readonly JsonSerializerOptions ProfileJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public ProfileExportResult ExportProfile(OrganizationProfile profile, string destinationFilePath)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (string.IsNullOrWhiteSpace(destinationFilePath))
        {
            return new ProfileExportResult
            {
                IsValid = false,
                ErrorMessage = "No export file path was provided.",
                Guidance = "Choose a valid .fopprofile.json file path before exporting."
            };
        }

        try
        {
            var envelope = new ExportedProfileEnvelope
            {
                Format = "FileOrganizerPro.Profile",
                SchemaVersion = DataMigrationService.CurrentSchemaVersion,
                ExportedAtUtc = DateTime.UtcNow,
                Profile = profile
            };

            var json = JsonSerializer.Serialize(envelope, ProfileJsonOptions);
            var bytes = Encoding.UTF8.GetBytes(json);

            Directory.CreateDirectory(Path.GetDirectoryName(destinationFilePath) ?? string.Empty);
            File.WriteAllBytes(destinationFilePath, bytes);

            return new ProfileExportResult
            {
                IsValid = true,
                FilePath = destinationFilePath
            };
        }
        catch (Exception ex)
        {
            var classified = ErrorClassifier.Classify(ex);
            return new ProfileExportResult
            {
                IsValid = false,
                ErrorMessage = classified.FriendlyMessage,
                Guidance = classified.RecoveryGuidance
            };
        }
    }

    public ProfileImportResult ImportProfile(string sourceFilePath)
    {
        ArgumentNullException.ThrowIfNull(sourceFilePath);

        if (!File.Exists(sourceFilePath))
        {
            return new ProfileImportResult
            {
                IsValid = false,
                ErrorMessage = $"The profile file was not found: {sourceFilePath}",
                Guidance = "Choose an existing .fopprofile.json file that was exported from File Organizer Pro."
            };
        }

        var fileInfo = new FileInfo(sourceFilePath);
        if (fileInfo.Length > MaxProfileBytes)
        {
            return new ProfileImportResult
            {
                IsValid = false,
                ErrorMessage = $"Profile file is too large ({PathSafetyGuard.FormatBytes(fileInfo.Length)}). Maximum is {PathSafetyGuard.FormatBytes(MaxProfileBytes)}.",
                Guidance = "Use a smaller profile file exported from File Organizer Pro."
            };
        }

        if (!string.Equals(fileInfo.Extension, ".fopprofile.json", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(fileInfo.Extension, ".json", StringComparison.OrdinalIgnoreCase))
        {
            return new ProfileImportResult
            {
                IsValid = false,
                ErrorMessage = "Unsupported profile file type.",
                Guidance = "Import only .fopprofile.json files exported by File Organizer Pro."
            };
        }

        try
        {
            var rawJson = File.ReadAllText(sourceFilePath, Encoding.UTF8);

            // Reject executable/script-like content before deserialization
            var executableScan = ScanForExecutableContent(rawJson);
            if (executableScan is not null)
            {
                return new ProfileImportResult
                {
                    IsValid = false,
                    ErrorMessage = executableScan,
                    Guidance = "File Organizer Pro never imports profiles that contain executable instructions."
                };
            }

            using var jsonDoc = JsonDocument.Parse(rawJson);
            var root = jsonDoc.RootElement;

            if (root.TryGetProperty("profile", out var profileProp) && profileProp.ValueKind == JsonValueKind.Object)
            {
                var profile = JsonSerializer.Deserialize<OrganizationProfile>(profileProp.GetRawText(), ProfileJsonOptions);
                if (profile is not null)
                {
                    return ValidateAndSanitizeProfile(profile);
                }
            }

            var directProfile = JsonSerializer.Deserialize<ExportedProfileEnvelope>(rawJson, ProfileJsonOptions);
            if (directProfile?.Profile is not null)
            {
                return ValidateAndSanitizeProfile(directProfile.Profile);
            }

            return new ProfileImportResult
            {
                IsValid = false,
                ErrorMessage = "The file does not contain a recognized File Organizer Pro profile.",
                Guidance = "Export a profile from File Organizer Pro first, then import that file."
            };
        }
        catch (JsonException)
        {
            return new ProfileImportResult
            {
                IsValid = false,
                ErrorMessage = "The profile file is not valid JSON.",
                Guidance = "Use a .fopprofile.json file exported from File Organizer Pro."
            };
        }
        catch (Exception ex)
        {
            var classified = ErrorClassifier.Classify(ex);
            return new ProfileImportResult
            {
                IsValid = false,
                ErrorMessage = classified.FriendlyMessage,
                Guidance = classified.RecoveryGuidance
            };
        }
    }

    public bool ValidateProfile(OrganizationProfile profile, out List<string> errors)
    {
        ArgumentNullException.ThrowIfNull(profile);
        errors = [];

        if (string.IsNullOrWhiteSpace(profile.Name))
        {
            errors.Add("Profile name is required.");
        }

        if (string.IsNullOrWhiteSpace(profile.SourceFolderPath) || !Directory.Exists(profile.SourceFolderPath))
        {
            errors.Add("A valid source folder must be selected.");
        }

        if (profile.Rules.Count == 0)
        {
            errors.Add("Add at least one organization rule before saving the profile.");
        }

        if (profile.CollisionPolicy == CollisionPolicy.Replace &&
            profile.OperationMode is OperationMode.Move or OperationMode.Copy)
        {
            errors.Add("Replace mode can silently overwrite existing files. Use Rename or Skip instead.");
        }

        return errors.Count == 0;
    }

    private ProfileImportResult ValidateAndSanitizeProfile(OrganizationProfile profile)
    {
        profile.Id = Guid.NewGuid().ToString("N");
        profile.AutoOrganizeInWatchMode = false; // Never import auto-organize opt-in; user must explicitly enable
        profile.IsPinned = false;

        if (!ValidateProfile(profile, out var errors))
        {
            return new ProfileImportResult
            {
                IsValid = false,
                ErrorMessage = string.Join(" ", errors),
                Guidance = "Fix the profile in File Organizer Pro and re-export it before importing."
            };
        }

        return new ProfileImportResult
        {
            IsValid = true,
            Profile = profile
        };
    }

    private static string? ScanForExecutableContent(string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return "The profile file is empty.";
        }

        var lower = rawJson.ToLowerInvariant();

        var dangerousTokens = new[]
        {
            "<script", "javascript:", "eval(", "expression(", "vbscript:", "onclick=", "onload=",
            "<iframe", "<object", "<embed", "cmd.exe", "powershell", "bash -c", "/bin/sh",
            "system(", "exec(", "passthru(", "shell_exec(", "<?php", "<%"
        };

        foreach (var token in dangerousTokens)
        {
            if (lower.Contains(token))
            {
                return $"Profile file contains disallowed executable content ({token}). File Organizer Pro never executes or imports instructions from filenames, file contents, or imported metadata.";
            }
        }

        return null;
    }
}
