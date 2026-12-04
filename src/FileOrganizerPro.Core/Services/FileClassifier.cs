using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public sealed record ClassificationMatch(
    string CategoryName,
    string DestinationFolderName,
    string BadgeKey,
    bool IsFallbackOther);

public static class FileClassifier
{
    public static ClassificationMatch? Classify(
        string fileName,
        IReadOnlyList<CategoryRule> rules,
        bool organizeUnmatchedToOther)
    {
        var extension = CategoryRule.NormalizeExtension(Path.GetExtension(fileName));

        if (!string.IsNullOrEmpty(extension))
        {
            foreach (var rule in rules)
            {
                if (!rule.IsEnabled || rule.IsFallbackOther)
                {
                    continue;
                }

                foreach (var candidateExt in rule.Extensions)
                {
                    if (string.Equals(
                            CategoryRule.NormalizeExtension(candidateExt),
                            extension,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        return new ClassificationMatch(
                            rule.CategoryName.Trim(),
                            rule.DestinationFolderName.Trim(),
                            string.IsNullOrWhiteSpace(rule.BadgeKey) ? "Custom" : rule.BadgeKey,
                            false);
                    }
                }
            }
        }

        if (!organizeUnmatchedToOther)
        {
            return null;
        }

        var fallbackRule = rules.FirstOrDefault(r => r.IsFallbackOther);
        if (fallbackRule is not null)
        {
            if (!fallbackRule.IsEnabled)
            {
                return null;
            }

            return new ClassificationMatch(
                fallbackRule.CategoryName.Trim(),
                fallbackRule.DestinationFolderName.Trim(),
                string.IsNullOrWhiteSpace(fallbackRule.BadgeKey) ? "Other" : fallbackRule.BadgeKey,
                true);
        }

        return new ClassificationMatch("Other", "Other", "Other", true);
    }
}
