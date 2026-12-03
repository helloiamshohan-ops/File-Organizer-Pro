using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.Core.Services;

public static class PreviewQueryService
{
    private const long OneMegabyte = 1024L * 1024L;
    private const long FiftyMegabytes = 50L * OneMegabyte;
    private const long FiveHundredMegabytes = 500L * OneMegabyte;

    public static IReadOnlyList<FilePreviewItem> Apply(
        IEnumerable<FilePreviewItem> sourceItems,
        PreviewFilterCriteria criteria,
        DateTime? referenceUtcNow = null)
    {
        ArgumentNullException.ThrowIfNull(sourceItems);
        ArgumentNullException.ThrowIfNull(criteria);

        var nowUtc = referenceUtcNow ?? DateTime.UtcNow;
        var query = sourceItems;

        query = criteria.QuickScope switch
        {
            PreviewQuickScope.WillOrganizeOnly => query.Where(i => i.WillChangeDisk),
            PreviewQuickScope.CollisionsOnly => query.Where(i => i.HasCollision),
            PreviewQuickScope.DuplicatesOnly => query.Where(i => i.IsExactDuplicate),
            PreviewQuickScope.SkippedOnly => query.Where(i => !i.WillChangeDisk),
            _ => query
        };

        if (!string.IsNullOrWhiteSpace(criteria.CategoryFilter) &&
            !string.Equals(criteria.CategoryFilter, "All", StringComparison.OrdinalIgnoreCase))
        {
            var cat = criteria.CategoryFilter.Trim();
            query = query.Where(i => string.Equals(i.CategoryName, cat, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(criteria.ExtensionFilter) &&
            !string.Equals(criteria.ExtensionFilter, "All", StringComparison.OrdinalIgnoreCase))
        {
            var rawExt = criteria.ExtensionFilter.Trim();
            var normalizedExt = string.Equals(rawExt, "(no ext)", StringComparison.OrdinalIgnoreCase)
                ? "(no ext)"
                : CategoryRule.NormalizeExtension(rawExt);

            if (!string.IsNullOrEmpty(normalizedExt))
            {
                query = query.Where(i => string.Equals(i.Extension, normalizedExt, StringComparison.OrdinalIgnoreCase));
            }
        }

        query = ApplySizeFilter(query, criteria);
        query = ApplyDateFilter(query, criteria, nowUtc);

        if (!string.IsNullOrWhiteSpace(criteria.SearchQuery))
        {
            var search = criteria.SearchQuery.Trim();
            query = query.Where(i =>
                i.FileName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                i.SourceRelativePath.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                i.PlannedDestinationRelativePath.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                i.CategoryName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                (i.Sha256Hash is not null && i.Sha256Hash.Contains(search, StringComparison.OrdinalIgnoreCase)));
        }

        IOrderedEnumerable<FilePreviewItem> ordered = (criteria.SortField, criteria.SortDescending) switch
        {
            (PreviewSortField.FileName, false) => query.OrderBy(i => i.FileName, StringComparer.OrdinalIgnoreCase),
            (PreviewSortField.FileName, true) => query.OrderByDescending(i => i.FileName, StringComparer.OrdinalIgnoreCase),

            (PreviewSortField.Category, false) => query.OrderBy(i => i.CategoryName, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.FileName, StringComparer.OrdinalIgnoreCase),
            (PreviewSortField.Category, true) => query.OrderByDescending(i => i.CategoryName, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.FileName, StringComparer.OrdinalIgnoreCase),

            (PreviewSortField.Extension, false) => query.OrderBy(i => i.Extension, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.FileName, StringComparer.OrdinalIgnoreCase),
            (PreviewSortField.Extension, true) => query.OrderByDescending(i => i.Extension, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.FileName, StringComparer.OrdinalIgnoreCase),

            (PreviewSortField.Size, false) => query.OrderBy(i => i.SizeBytes).ThenBy(i => i.FileName, StringComparer.OrdinalIgnoreCase),
            (PreviewSortField.Size, true) => query.OrderByDescending(i => i.SizeBytes).ThenBy(i => i.FileName, StringComparer.OrdinalIgnoreCase),

            (PreviewSortField.ModifiedDate, false) => query.OrderBy(i => i.LastModifiedUtc).ThenBy(i => i.FileName, StringComparer.OrdinalIgnoreCase),
            (PreviewSortField.ModifiedDate, true) => query.OrderByDescending(i => i.LastModifiedUtc).ThenBy(i => i.FileName, StringComparer.OrdinalIgnoreCase),

            (PreviewSortField.SourceRelativePath, false) => query.OrderBy(i => i.SourceRelativePath, StringComparer.OrdinalIgnoreCase),
            (PreviewSortField.SourceRelativePath, true) => query.OrderByDescending(i => i.SourceRelativePath, StringComparer.OrdinalIgnoreCase),

            (PreviewSortField.DestinationRelativePath, false) => query.OrderBy(i => i.PlannedDestinationRelativePath, StringComparer.OrdinalIgnoreCase),
            (PreviewSortField.DestinationRelativePath, true) => query.OrderByDescending(i => i.PlannedDestinationRelativePath, StringComparer.OrdinalIgnoreCase),

            (PreviewSortField.Action, false) => query.OrderBy(i => i.ActionDisplayLabel, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.FileName, StringComparer.OrdinalIgnoreCase),
            (PreviewSortField.Action, true) => query.OrderByDescending(i => i.ActionDisplayLabel, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.FileName, StringComparer.OrdinalIgnoreCase),

            _ => query.OrderBy(i => i.FileName, StringComparer.OrdinalIgnoreCase)
        };

        return ordered.ToList();
    }

    private static IEnumerable<FilePreviewItem> ApplySizeFilter(
        IEnumerable<FilePreviewItem> items,
        PreviewFilterCriteria criteria)
    {
        items = criteria.SizePreset switch
        {
            SizeFilterPreset.Under1MB => items.Where(i => i.SizeBytes < OneMegabyte),
            SizeFilterPreset.From1MBTo50MB => items.Where(i => i.SizeBytes >= OneMegabyte && i.SizeBytes <= FiftyMegabytes),
            SizeFilterPreset.From50MBTo500MB => items.Where(i => i.SizeBytes > FiftyMegabytes && i.SizeBytes <= FiveHundredMegabytes),
            SizeFilterPreset.Over500MB => items.Where(i => i.SizeBytes > FiveHundredMegabytes),
            _ => items
        };

        if (criteria.MinSizeBytes.HasValue)
        {
            items = items.Where(i => i.SizeBytes >= criteria.MinSizeBytes.Value);
        }

        if (criteria.MaxSizeBytes.HasValue)
        {
            items = items.Where(i => i.SizeBytes <= criteria.MaxSizeBytes.Value);
        }

        return items;
    }

    private static IEnumerable<FilePreviewItem> ApplyDateFilter(
        IEnumerable<FilePreviewItem> items,
        PreviewFilterCriteria criteria,
        DateTime nowUtc)
    {
        items = criteria.DatePreset switch
        {
            DateFilterPreset.Today => items.Where(i => i.LastModifiedUtc >= nowUtc.Date),
            DateFilterPreset.Last7Days => items.Where(i => i.LastModifiedUtc >= nowUtc.AddDays(-7)),
            DateFilterPreset.Last30Days => items.Where(i => i.LastModifiedUtc >= nowUtc.AddDays(-30)),
            DateFilterPreset.LastYear => items.Where(i => i.LastModifiedUtc >= nowUtc.AddDays(-365)),
            DateFilterPreset.OlderThanOneYear => items.Where(i => i.LastModifiedUtc < nowUtc.AddDays(-365)),
            _ => items
        };

        if (criteria.ModifiedAfterUtc.HasValue)
        {
            items = items.Where(i => i.LastModifiedUtc >= criteria.ModifiedAfterUtc.Value);
        }

        if (criteria.ModifiedBeforeUtc.HasValue)
        {
            items = items.Where(i => i.LastModifiedUtc <= criteria.ModifiedBeforeUtc.Value);
        }

        return items;
    }
}
