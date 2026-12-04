using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public static class RuleConflictAnalyzer
{
    public static IReadOnlyList<RuleConflictWarning> Analyze(IReadOnlyList<AdvancedOrganizationRule>? rules)
    {
        if (rules is null || rules.Count == 0)
        {
            return
            [
                new RuleConflictWarning(
                    string.Empty,
                    "Rule List",
                    RuleConflictSeverity.Error,
                    "No organization rules are configured.",
                    "Add at least one rule or reset to the default categories.")
            ];
        }

        var warnings = new List<RuleConflictWarning>();
        var orderedEnabled = rules
            .Where(r => r.IsEnabled && !r.IsFallbackRule)
            .OrderBy(r => r.Priority)
            .ToList();

        foreach (var rule in rules)
        {
            var label = string.IsNullOrWhiteSpace(rule.Name)
                ? (string.IsNullOrWhiteSpace(rule.CategoryName) ? "Unnamed Rule" : rule.CategoryName.Trim())
                : rule.Name.Trim();

            if (string.IsNullOrWhiteSpace(rule.Name) && string.IsNullOrWhiteSpace(rule.CategoryName))
            {
                warnings.Add(new RuleConflictWarning(
                    rule.Id,
                    label,
                    RuleConflictSeverity.Error,
                    "Rule is missing a name and category.",
                    "Enter a descriptive rule name and category label."));
            }

            var folderError = RuleValidator.ValidateFolderName(rule.DestinationFolderName);
            if (folderError is not null)
            {
                warnings.Add(new RuleConflictWarning(
                    rule.Id,
                    label,
                    RuleConflictSeverity.Error,
                    folderError,
                    "Enter a valid Windows folder name without path separators or reserved device names."));
            }

            if (rule.IsFallbackRule || !rule.IsEnabled)
            {
                continue;
            }

            var hasAnyCondition =
                rule.Extensions.Count > 0 ||
                !string.IsNullOrWhiteSpace(rule.FileNamePattern) ||
                rule.MinSizeBytes.HasValue ||
                rule.MaxSizeBytes.HasValue ||
                rule.ModifiedWithinDays.HasValue ||
                rule.OlderThanDays.HasValue ||
                !string.IsNullOrWhiteSpace(rule.SourceFolderPattern);

            if (!hasAnyCondition)
            {
                warnings.Add(new RuleConflictWarning(
                    rule.Id,
                    label,
                    RuleConflictSeverity.Error,
                    $"Rule '{label}' is enabled but has no matching conditions.",
                    "Add at least one condition (such as extensions, a filename pattern, file size, or modified age), or disable the rule."));
            }

            if (rule.MinSizeBytes.HasValue && rule.MinSizeBytes.Value < 0)
            {
                warnings.Add(new RuleConflictWarning(
                    rule.Id,
                    label,
                    RuleConflictSeverity.Error,
                    $"Rule '{label}' has a negative minimum file size.",
                    "Set minimum size to 0 or a positive value."));
            }

            if (rule.MinSizeBytes.HasValue && rule.MaxSizeBytes.HasValue && rule.MinSizeBytes.Value > rule.MaxSizeBytes.Value)
            {
                warnings.Add(new RuleConflictWarning(
                    rule.Id,
                    label,
                    RuleConflictSeverity.Error,
                    $"Rule '{label}' is unreachable because its minimum size ({PathSafetyGuard.FormatBytes(rule.MinSizeBytes.Value)}) is greater than its maximum size ({PathSafetyGuard.FormatBytes(rule.MaxSizeBytes.Value)}).",
                    "Make minimum size smaller than or equal to maximum size."));
            }

            if (rule.ModifiedWithinDays.HasValue && rule.OlderThanDays.HasValue &&
                rule.ModifiedWithinDays.Value <= rule.OlderThanDays.Value)
            {
                warnings.Add(new RuleConflictWarning(
                    rule.Id,
                    label,
                    RuleConflictSeverity.Error,
                    $"Rule '{label}' is unreachable because a file cannot be both modified within {rule.ModifiedWithinDays.Value} day(s) and older than {rule.OlderThanDays.Value} day(s).",
                    "Use either 'Modified within days' or 'Older than days', or widen the range so they overlap."));
            }
        }

        for (var i = 0; i < orderedEnabled.Count; i++)
        {
            var lower = orderedEnabled[i];
            var lowerLabel = string.IsNullOrWhiteSpace(lower.Name) ? lower.CategoryName : lower.Name.Trim();

            for (var j = 0; j < i; j++)
            {
                var higher = orderedEnabled[j];
                var higherLabel = string.IsNullOrWhiteSpace(higher.Name) ? higher.CategoryName : higher.Name.Trim();

                if (RuleCompletelyShadows(higher, lower))
                {
                    warnings.Add(new RuleConflictWarning(
                        lower.Id,
                        lowerLabel,
                        RuleConflictSeverity.Warning,
                        $"Rule '{lowerLabel}' (Priority {lower.Priority}) is unreachable because higher-priority rule '{higherLabel}' (Priority {higher.Priority}) already matches all of its files first.",
                        $"Move '{lowerLabel}' above '{higherLabel}' (give '{lowerLabel}' a lower priority number than {higher.Priority}) so specific rules run before general rules."));
                    break;
                }
            }
        }

        return warnings;
    }

    private static bool RuleCompletelyShadows(AdvancedOrganizationRule higher, AdvancedOrganizationRule lower)
    {
        // Higher rule can shadow lower rule only if every constraint on Higher is absent OR broader-or-equal to Lower.
        if (higher.Extensions.Count > 0)
        {
            if (lower.Extensions.Count == 0)
            {
                return false;
            }

            var higherExts = higher.Extensions
                .Select(CategoryRule.NormalizeExtension)
                .Where(e => !string.IsNullOrEmpty(e))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var lowerExts = lower.Extensions
                .Select(CategoryRule.NormalizeExtension)
                .Where(e => !string.IsNullOrEmpty(e))
                .ToList();

            if (lowerExts.Count == 0 || !lowerExts.All(higherExts.Contains))
            {
                return false;
            }
        }

        if (!string.IsNullOrWhiteSpace(higher.FileNamePattern) &&
            !string.Equals(higher.FileNamePattern.Trim(), lower.FileNamePattern?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(higher.SourceFolderPattern) &&
            !string.Equals(higher.SourceFolderPattern.Trim(), lower.SourceFolderPattern?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (higher.MinSizeBytes.HasValue)
        {
            if (!lower.MinSizeBytes.HasValue || lower.MinSizeBytes.Value < higher.MinSizeBytes.Value)
            {
                return false;
            }
        }

        if (higher.MaxSizeBytes.HasValue)
        {
            if (!lower.MaxSizeBytes.HasValue || lower.MaxSizeBytes.Value > higher.MaxSizeBytes.Value)
            {
                return false;
            }
        }

        if (higher.ModifiedWithinDays.HasValue)
        {
            if (!lower.ModifiedWithinDays.HasValue || lower.ModifiedWithinDays.Value > higher.ModifiedWithinDays.Value)
            {
                return false;
            }
        }

        if (higher.OlderThanDays.HasValue)
        {
            if (!lower.OlderThanDays.HasValue || lower.OlderThanDays.Value < higher.OlderThanDays.Value)
            {
                return false;
            }
        }

        // Ensure higher actually has at least one active condition so an invalid empty rule doesn't trigger shadow warnings.
        return higher.Extensions.Count > 0 ||
               !string.IsNullOrWhiteSpace(higher.FileNamePattern) ||
               higher.MinSizeBytes.HasValue ||
               higher.MaxSizeBytes.HasValue ||
               higher.ModifiedWithinDays.HasValue ||
               higher.OlderThanDays.HasValue ||
               !string.IsNullOrWhiteSpace(higher.SourceFolderPattern);
    }
}
