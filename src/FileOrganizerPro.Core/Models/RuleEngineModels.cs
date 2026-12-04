using System.Text.Json.Serialization;
using FileOrganizerPro.Core.Services;

namespace FileOrganizerPro.Core.Models;

public enum RuleConflictSeverity
{
    Warning,
    Error
}

public sealed class AdvancedOrganizationRule
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Name { get; set; } = string.Empty;

    public int Priority { get; set; } = 100;

    public bool IsEnabled { get; set; } = true;

    public bool IsFallbackRule { get; set; }

    public List<string> Extensions { get; set; } = [];

    public string? FileNamePattern { get; set; }

    public long? MinSizeBytes { get; set; }

    public long? MaxSizeBytes { get; set; }

    public int? ModifiedWithinDays { get; set; }

    public int? OlderThanDays { get; set; }

    public string? SourceFolderPattern { get; set; }

    public string CategoryName { get; set; } = string.Empty;

    public string DestinationFolderName { get; set; } = string.Empty;

    public string BadgeKey { get; set; } = "Other";

    [JsonIgnore]
    public string ConditionsSummary
    {
        get
        {
            if (IsFallbackRule)
            {
                return "Matches any remaining file not matched by higher-priority rules";
            }

            var parts = new List<string>();
            if (Extensions.Count > 0)
            {
                var sample = Extensions.Count <= 5
                    ? string.Join(", ", Extensions)
                    : $"{string.Join(", ", Extensions.Take(5))} (+{Extensions.Count - 5} more)";
                parts.Add($"Ext: {sample}");
            }

            if (!string.IsNullOrWhiteSpace(FileNamePattern))
            {
                parts.Add($"Name: '{FileNamePattern.Trim()}'");
            }

            if (MinSizeBytes.HasValue || MaxSizeBytes.HasValue)
            {
                var minStr = MinSizeBytes.HasValue ? PathSafetyGuard.FormatBytes(MinSizeBytes.Value) : "0 B";
                var maxStr = MaxSizeBytes.HasValue ? PathSafetyGuard.FormatBytes(MaxSizeBytes.Value) : "Any";
                parts.Add($"Size: {minStr} – {maxStr}");
            }

            if (ModifiedWithinDays.HasValue)
            {
                parts.Add($"Modified <= {ModifiedWithinDays.Value}d ago");
            }

            if (OlderThanDays.HasValue)
            {
                parts.Add($"Older than {OlderThanDays.Value}d");
            }

            if (!string.IsNullOrWhiteSpace(SourceFolderPattern))
            {
                parts.Add($"Folder: '{SourceFolderPattern.Trim()}'");
            }

            return parts.Count == 0 ? "No conditions set" : string.Join(" AND ", parts);
        }
    }

    public AdvancedOrganizationRule Clone()
    {
        return new AdvancedOrganizationRule
        {
            Id = Id,
            Name = Name,
            Priority = Priority,
            IsEnabled = IsEnabled,
            IsFallbackRule = IsFallbackRule,
            Extensions = [.. Extensions],
            FileNamePattern = FileNamePattern,
            MinSizeBytes = MinSizeBytes,
            MaxSizeBytes = MaxSizeBytes,
            ModifiedWithinDays = ModifiedWithinDays,
            OlderThanDays = OlderThanDays,
            SourceFolderPattern = SourceFolderPattern,
            CategoryName = CategoryName,
            DestinationFolderName = DestinationFolderName,
            BadgeKey = BadgeKey
        };
    }

    public static AdvancedOrganizationRule FromCategoryRule(CategoryRule legacyRule, int priority)
    {
        ArgumentNullException.ThrowIfNull(legacyRule);
        return new AdvancedOrganizationRule
        {
            Id = legacyRule.Id,
            Name = legacyRule.CategoryName,
            Priority = legacyRule.IsFallbackOther ? 9999 : priority,
            IsEnabled = legacyRule.IsEnabled,
            IsFallbackRule = legacyRule.IsFallbackOther,
            Extensions = legacyRule.Extensions.Select(CategoryRule.NormalizeExtension).Where(e => !string.IsNullOrEmpty(e)).ToList(),
            CategoryName = legacyRule.CategoryName,
            DestinationFolderName = legacyRule.DestinationFolderName,
            BadgeKey = legacyRule.BadgeKey
        };
    }

    public CategoryRule ToCategoryRule()
    {
        return new CategoryRule
        {
            Id = Id,
            CategoryName = string.IsNullOrWhiteSpace(CategoryName) ? Name : CategoryName,
            DestinationFolderName = DestinationFolderName,
            Extensions = [.. Extensions],
            IsEnabled = IsEnabled,
            IsFallbackOther = IsFallbackRule,
            BadgeKey = BadgeKey
        };
    }
}

public sealed record FileRuleEvaluationContext(
    string FileName,
    string Extension,
    long SizeBytes,
    DateTime LastModifiedUtc,
    string SourceDirectoryName,
    DateTime ReferenceUtcNow);

public sealed record RuleEvaluationMatch(
    string RuleId,
    string RuleName,
    int Priority,
    string CategoryName,
    string DestinationFolderName,
    string BadgeKey,
    bool IsFallbackRule,
    string Explanation);

public sealed record RuleConflictWarning(
    string RuleId,
    string RuleName,
    RuleConflictSeverity Severity,
    string Issue,
    string SuggestedFix);
