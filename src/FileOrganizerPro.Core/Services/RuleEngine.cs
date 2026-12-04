using System.Text.RegularExpressions;
using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public static class RuleEngine
{
    private const int MaxPatternLength = 128;

    public static RuleEvaluationMatch? Evaluate(
        FileRuleEvaluationContext context,
        IReadOnlyList<AdvancedOrganizationRule> rules,
        bool organizeUnmatchedToOther)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(rules);

        var normalizedExt = CategoryRule.NormalizeExtension(context.Extension);

        var orderedNonFallback = rules
            .Where(r => r.IsEnabled && !r.IsFallbackRule)
            .OrderBy(r => r.Priority)
            .ToList();

        foreach (var rule in orderedNonFallback)
        {
            if (TryMatchRule(rule, context, normalizedExt, out var reasons))
            {
                var ruleLabel = string.IsNullOrWhiteSpace(rule.Name) ? rule.CategoryName : rule.Name.Trim();
                var category = string.IsNullOrWhiteSpace(rule.CategoryName) ? ruleLabel : rule.CategoryName.Trim();
                var explanation = $"Rule '{ruleLabel}' (Priority {rule.Priority}): matched {string.Join(", ", reasons)}.";

                return new RuleEvaluationMatch(
                    rule.Id,
                    ruleLabel,
                    rule.Priority,
                    category,
                    rule.DestinationFolderName.Trim(),
                    string.IsNullOrWhiteSpace(rule.BadgeKey) ? "Custom" : rule.BadgeKey,
                    false,
                    explanation);
            }
        }

        if (!organizeUnmatchedToOther)
        {
            return null;
        }

        var fallback = rules
            .Where(r => r.IsFallbackRule)
            .OrderBy(r => r.Priority)
            .FirstOrDefault();

        if (fallback is not null)
        {
            if (!fallback.IsEnabled)
            {
                return null;
            }

            var fallbackName = string.IsNullOrWhiteSpace(fallback.Name) ? fallback.CategoryName : fallback.Name.Trim();
            var fallbackCat = string.IsNullOrWhiteSpace(fallback.CategoryName) ? "Other" : fallback.CategoryName.Trim();

            return new RuleEvaluationMatch(
                fallback.Id,
                fallbackName,
                fallback.Priority,
                fallbackCat,
                fallback.DestinationFolderName.Trim(),
                string.IsNullOrWhiteSpace(fallback.BadgeKey) ? "Other" : fallback.BadgeKey,
                true,
                $"Fallback rule '{fallbackName}': no higher-priority rule matched this file.");
        }

        return new RuleEvaluationMatch(
            "cat-other",
            "Other",
            9999,
            "Other",
            "Other",
            "Other",
            true,
            "Default 'Other' category: no specific rule matched this file.");
    }

    public static bool MatchesPattern(string input, string? rawPattern)
    {
        if (string.IsNullOrWhiteSpace(rawPattern))
        {
            return true;
        }

        var pattern = rawPattern.Trim();
        if (pattern.Length > MaxPatternLength)
        {
            pattern = pattern[..MaxPatternLength];
        }

        if (!pattern.Contains('*') && !pattern.Contains('?'))
        {
            return input.Contains(pattern, StringComparison.OrdinalIgnoreCase);
        }

        var escaped = Regex.Escape(pattern)
            .Replace("\\*", ".*", StringComparison.Ordinal)
            .Replace("\\?", ".", StringComparison.Ordinal);

        return Regex.IsMatch(
            input,
            $"^{escaped}$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    }

    private static bool TryMatchRule(
        AdvancedOrganizationRule rule,
        FileRuleEvaluationContext context,
        string normalizedExt,
        out List<string> matchedReasons)
    {
        matchedReasons = [];
        var hasAnyCondition = false;

        if (rule.Extensions.Count > 0)
        {
            hasAnyCondition = true;
            if (string.IsNullOrEmpty(normalizedExt))
            {
                return false;
            }

            var extMatched = rule.Extensions.Any(ext =>
                string.Equals(CategoryRule.NormalizeExtension(ext), normalizedExt, StringComparison.OrdinalIgnoreCase));

            if (!extMatched)
            {
                return false;
            }

            matchedReasons.Add($"extension {normalizedExt}");
        }

        if (!string.IsNullOrWhiteSpace(rule.FileNamePattern))
        {
            hasAnyCondition = true;
            if (!MatchesPattern(context.FileName, rule.FileNamePattern))
            {
                return false;
            }

            matchedReasons.Add($"name '{rule.FileNamePattern.Trim()}'");
        }

        if (rule.MinSizeBytes.HasValue)
        {
            hasAnyCondition = true;
            if (context.SizeBytes < rule.MinSizeBytes.Value)
            {
                return false;
            }

            matchedReasons.Add($"size >= {PathSafetyGuard.FormatBytes(rule.MinSizeBytes.Value)}");
        }

        if (rule.MaxSizeBytes.HasValue)
        {
            hasAnyCondition = true;
            if (context.SizeBytes > rule.MaxSizeBytes.Value)
            {
                return false;
            }

            matchedReasons.Add($"size <= {PathSafetyGuard.FormatBytes(rule.MaxSizeBytes.Value)}");
        }

        var ageDays = (context.ReferenceUtcNow - context.LastModifiedUtc).TotalDays;

        if (rule.ModifiedWithinDays.HasValue)
        {
            hasAnyCondition = true;
            if (ageDays > rule.ModifiedWithinDays.Value)
            {
                return false;
            }

            matchedReasons.Add($"modified within {rule.ModifiedWithinDays.Value}d");
        }

        if (rule.OlderThanDays.HasValue)
        {
            hasAnyCondition = true;
            if (ageDays < rule.OlderThanDays.Value)
            {
                return false;
            }

            matchedReasons.Add($"older than {rule.OlderThanDays.Value}d");
        }

        if (!string.IsNullOrWhiteSpace(rule.SourceFolderPattern))
        {
            hasAnyCondition = true;
            if (!MatchesPattern(context.SourceDirectoryName, rule.SourceFolderPattern))
            {
                return false;
            }

            matchedReasons.Add($"source folder '{rule.SourceFolderPattern.Trim()}'");
        }

        return hasAnyCondition;
    }
}
