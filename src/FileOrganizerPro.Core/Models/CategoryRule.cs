using System.Text.Json.Serialization;

namespace FileOrganizerPro.Core.Models;

public sealed class CategoryRule
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string CategoryName { get; set; } = string.Empty;

    public string DestinationFolderName { get; set; } = string.Empty;

    public List<string> Extensions { get; set; } = [];

    public bool IsEnabled { get; set; } = true;

    public bool IsFallbackOther { get; set; }

    public string BadgeKey { get; set; } = "Other";

    [JsonIgnore]
    public string ExtensionsDisplay =>
        IsFallbackOther
            ? "All unmatched file types"
            : string.Join(", ", Extensions);

    public CategoryRule Clone()
    {
        return new CategoryRule
        {
            Id = Id,
            CategoryName = CategoryName,
            DestinationFolderName = DestinationFolderName,
            Extensions = [.. Extensions],
            IsEnabled = IsEnabled,
            IsFallbackOther = IsFallbackOther,
            BadgeKey = BadgeKey
        };
    }

    public static List<string> ParseExtensions(string? rawInput)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
        {
            return [];
        }

        var parts = rawInput.Split([',', ';', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        var normalized = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rawPart in parts)
        {
            var cleaned = NormalizeExtension(rawPart);
            if (!string.IsNullOrEmpty(cleaned) && seen.Add(cleaned))
            {
                normalized.Add(cleaned);
            }
        }

        return normalized;
    }

    public static string NormalizeExtension(string? extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
        {
            return string.Empty;
        }

        var trimmed = extension.Trim().TrimStart('*');
        if (string.IsNullOrWhiteSpace(trimmed) || trimmed == ".")
        {
            return string.Empty;
        }

        if (!trimmed.StartsWith('.'))
        {
            trimmed = "." + trimmed;
        }

        return trimmed.ToLowerInvariant();
    }
}
