using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.App.ViewModels;

public enum NavigationSection
{
    Home,
    Preview,
    ReviewAndOrganize,
    ResultsAndUndo,
    Settings,
    About
}

public enum ResultOutcomeFilter
{
    All,
    Succeeded,
    Failed,
    Skipped,
    Cancelled
}

public sealed record OptionChoice<T>(T Value, string Label, string? Description = null)
{
    public override string ToString() => Label;
}

public static class UiOptionCatalog
{
    public static IReadOnlyList<OptionChoice<OperationMode>> OperationModes { get; } =
    [
        new(OperationMode.Move, "Move files (recommended)", "Moves files into category folders and removes them from the loose folder."),
        new(OperationMode.Copy, "Copy files", "Creates organized copies in category folders while keeping original files in place.")
    ];

    public static IReadOnlyList<OptionChoice<CollisionPolicy>> CollisionPolicies { get; } =
    [
        new(CollisionPolicy.Rename, "Rename incoming file (safe default)", "Adds a number like 'report (1).pdf' so existing files are never overwritten."),
        new(CollisionPolicy.Skip, "Skip conflicting file", "Leaves the file where it is whenever a file with the same name already exists."),
        new(CollisionPolicy.Replace, "Replace existing file (requires confirmation)", "Overwrites the existing destination file after a separate confirmation.")
    ];

    public static IReadOnlyList<OptionChoice<SizeFilterPreset>> SizePresets { get; } =
    [
        new(SizeFilterPreset.AnySize, "Any file size"),
        new(SizeFilterPreset.Under1MB, "Under 1 MB"),
        new(SizeFilterPreset.From1MBTo50MB, "1 MB – 50 MB"),
        new(SizeFilterPreset.From50MBTo500MB, "50 MB – 500 MB"),
        new(SizeFilterPreset.Over500MB, "Larger than 500 MB")
    ];

    public static IReadOnlyList<OptionChoice<DateFilterPreset>> DatePresets { get; } =
    [
        new(DateFilterPreset.AnyTime, "Any modified date"),
        new(DateFilterPreset.Today, "Modified today"),
        new(DateFilterPreset.Last7Days, "Last 7 days"),
        new(DateFilterPreset.Last30Days, "Last 30 days"),
        new(DateFilterPreset.LastYear, "Within the past year"),
        new(DateFilterPreset.OlderThanOneYear, "Older than 1 year")
    ];

    public static IReadOnlyList<OptionChoice<PreviewQuickScope>> QuickScopes { get; } =
    [
        new(PreviewQuickScope.AllFiles, "All scanned files"),
        new(PreviewQuickScope.WillOrganizeOnly, "Files that will change"),
        new(PreviewQuickScope.CollisionsOnly, "Name conflicts only"),
        new(PreviewQuickScope.DuplicatesOnly, "Exact duplicates only"),
        new(PreviewQuickScope.SkippedOnly, "Skipped files only")
    ];

    public static IReadOnlyList<OptionChoice<PreviewSortField>> SortFields { get; } =
    [
        new(PreviewSortField.FileName, "File name"),
        new(PreviewSortField.Category, "Category"),
        new(PreviewSortField.Extension, "Extension"),
        new(PreviewSortField.Size, "File size"),
        new(PreviewSortField.ModifiedDate, "Modified date"),
        new(PreviewSortField.SourceRelativePath, "Source path"),
        new(PreviewSortField.DestinationRelativePath, "Planned destination"),
        new(PreviewSortField.Action, "Planned action")
    ];

    public static IReadOnlyList<OptionChoice<ResultOutcomeFilter>> ResultOutcomeFilters { get; } =
    [
        new(ResultOutcomeFilter.All, "All items"),
        new(ResultOutcomeFilter.Succeeded, "Succeeded only"),
        new(ResultOutcomeFilter.Failed, "Failed only"),
        new(ResultOutcomeFilter.Skipped, "Skipped only"),
        new(ResultOutcomeFilter.Cancelled, "Cancelled only")
    ];

    public static IReadOnlyList<OptionChoice<AppTheme>> Themes { get; } =
    [
        new(AppTheme.Light, "Light theme"),
        new(AppTheme.Dark, "Dark theme")
    ];
}
