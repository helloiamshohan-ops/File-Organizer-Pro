using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public sealed record RuleValidationResult(bool IsValid, IReadOnlyList<string> Errors)
{
    public static RuleValidationResult Success() => new(true, []);
}

public static class RuleValidator
{
    private static readonly HashSet<string> ReservedWindowsNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    private static readonly char[] InvalidWindowsFolderChars =
        ['\\', '/', ':', '*', '?', '"', '<', '>', '|'];

    public static RuleValidationResult ValidateRules(IReadOnlyList<CategoryRule>? rules)
    {
        var errors = new List<string>();
        if (rules is null || rules.Count == 0)
        {
            errors.Add("At least one category rule must be configured.");
            return new RuleValidationResult(false, errors);
        }

        var categoryNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenExtensions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rule in rules)
        {
            var label = string.IsNullOrWhiteSpace(rule.CategoryName)
                ? "Unnamed category"
                : rule.CategoryName.Trim();

            if (string.IsNullOrWhiteSpace(rule.CategoryName))
            {
                errors.Add("Every category must have a name.");
            }
            else if (!categoryNames.Add(rule.CategoryName.Trim()))
            {
                errors.Add($"Duplicate category name '{rule.CategoryName.Trim()}'. Each category name must be unique.");
            }

            var folderError = ValidateFolderName(rule.DestinationFolderName);
            if (folderError is not null)
            {
                errors.Add($"Category '{label}': {folderError}");
            }

            if (!rule.IsFallbackOther && rule.IsEnabled && rule.Extensions.Count == 0)
            {
                errors.Add($"Category '{label}' is enabled but has no file extensions assigned.");
            }

            if (rule.IsFallbackOther)
            {
                continue;
            }

            foreach (var ext in rule.Extensions)
            {
                var normalized = CategoryRule.NormalizeExtension(ext);
                if (string.IsNullOrEmpty(normalized) || normalized.IndexOfAny(InvalidWindowsFolderChars) >= 0)
                {
                    errors.Add($"Category '{label}' contains an invalid extension '{ext}'.");
                    continue;
                }

                if (!rule.IsEnabled)
                {
                    continue;
                }

                if (seenExtensions.TryGetValue(normalized, out var existingCategory))
                {
                    errors.Add($"Extension '{normalized}' is assigned to both '{existingCategory}' and '{label}'.");
                }
                else
                {
                    seenExtensions[normalized] = label;
                }
            }
        }

        return new RuleValidationResult(errors.Count == 0, errors);
    }

    public static string? ValidateFolderName(string? folderName)
    {
        if (string.IsNullOrWhiteSpace(folderName))
        {
            return "Destination folder name cannot be empty.";
        }

        if (folderName.EndsWith(' ') || folderName.EndsWith('.'))
        {
            return "Destination folder name cannot end with a space or a period on Windows.";
        }

        var trimmed = folderName.Trim();
        if (trimmed is "." or "..")
        {
            return "Destination folder name cannot be '.' or '..'.";
        }

        if (trimmed.Length > 100)
        {
            return "Destination folder name must be 100 characters or fewer.";
        }

        if (trimmed.IndexOfAny(InvalidWindowsFolderChars) >= 0 || trimmed.Any(c => char.IsControl(c)))
        {
            return "Destination folder name cannot contain path separators or reserved characters (\\ / : * ? \" < > |).";
        }

        var stem = trimmed.Split('.')[0];
        if (ReservedWindowsNames.Contains(stem))
        {
            return $"'{trimmed}' is a reserved Windows system name and cannot be used as a folder name.";
        }

        return null;
    }
}
