using FileOrganizerPro.Core.Services;

namespace FileOrganizerPro.Core.Models;

public sealed class AppSettings
{
    public AppTheme Theme { get; set; } = AppTheme.Light;

    public OperationMode DefaultOperationMode { get; set; } = OperationMode.Move;

    public CollisionPolicy DefaultCollisionPolicy { get; set; } = CollisionPolicy.Rename;

    public bool IncludeSubfoldersByDefault { get; set; }

    public bool DetectDuplicatesByDefault { get; set; }

    public bool OrganizeUnmatchedToOther { get; set; } = true;

    public bool SkipHiddenAndSystemFiles { get; set; } = true;

    public List<string> RecentFolders { get; set; } = [];

    public List<CategoryRule> CategoryRules { get; set; } = DefaultRulesProvider.CreateDefaultRules();

    public AppSettings Clone()
    {
        return new AppSettings
        {
            Theme = Theme,
            DefaultOperationMode = DefaultOperationMode,
            DefaultCollisionPolicy = DefaultCollisionPolicy,
            IncludeSubfoldersByDefault = IncludeSubfoldersByDefault,
            DetectDuplicatesByDefault = DetectDuplicatesByDefault,
            OrganizeUnmatchedToOther = OrganizeUnmatchedToOther,
            SkipHiddenAndSystemFiles = SkipHiddenAndSystemFiles,
            RecentFolders = [.. RecentFolders],
            CategoryRules = CategoryRules.Select(r => r.Clone()).ToList()
        };
    }
}
