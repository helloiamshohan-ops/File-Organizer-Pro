namespace FileOrganizerPro.Core.Models;

public sealed class PreviewFilterCriteria
{
    public string SearchQuery { get; init; } = string.Empty;

    public string? CategoryFilter { get; init; }

    public string? ExtensionFilter { get; init; }

    public SizeFilterPreset SizePreset { get; init; } = SizeFilterPreset.AnySize;

    public long? MinSizeBytes { get; init; }

    public long? MaxSizeBytes { get; init; }

    public DateFilterPreset DatePreset { get; init; } = DateFilterPreset.AnyTime;

    public DateTime? ModifiedAfterUtc { get; init; }

    public DateTime? ModifiedBeforeUtc { get; init; }

    public PreviewQuickScope QuickScope { get; init; } = PreviewQuickScope.AllFiles;

    public PreviewSortField SortField { get; init; } = PreviewSortField.FileName;

    public bool SortDescending { get; init; }
}
