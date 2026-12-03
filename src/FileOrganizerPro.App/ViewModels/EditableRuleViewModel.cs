using FileOrganizerPro.App.Infrastructure;
using FileOrganizerPro.Core.Models;

namespace FileOrganizerPro.App.ViewModels;

public sealed class EditableRuleViewModel : ObservableObject
{
    private string _categoryName;
    private string _destinationFolderName;
    private string _extensionsText;
    private bool _isEnabled;

    public EditableRuleViewModel(CategoryRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        Id = rule.Id;
        BadgeKey = string.IsNullOrWhiteSpace(rule.BadgeKey) ? "Custom" : rule.BadgeKey;
        IsFallbackOther = rule.IsFallbackOther;
        _categoryName = rule.CategoryName;
        _destinationFolderName = rule.DestinationFolderName;
        _isEnabled = rule.IsEnabled;
        _extensionsText = rule.IsFallbackOther
            ? "All unmatched extensions"
            : string.Join(", ", rule.Extensions);
    }

    public string Id { get; }

    public string BadgeKey { get; }

    public bool IsFallbackOther { get; }

    public bool CanEditExtensions => !IsFallbackOther;

    public bool CanRemoveRule => !IsFallbackOther;

    public string CategoryName
    {
        get => _categoryName;
        set => SetProperty(ref _categoryName, value);
    }

    public string DestinationFolderName
    {
        get => _destinationFolderName;
        set => SetProperty(ref _destinationFolderName, value);
    }

    public string ExtensionsText
    {
        get => _extensionsText;
        set
        {
            if (!IsFallbackOther)
            {
                SetProperty(ref _extensionsText, value);
            }
        }
    }

    public bool IsEnabled
    {
        get => _isEnabled;
        set => SetProperty(ref _isEnabled, value);
    }

    public CategoryRule ToCategoryRule()
    {
        return new CategoryRule
        {
            Id = Id,
            CategoryName = CategoryName.Trim(),
            DestinationFolderName = DestinationFolderName.Trim(),
            BadgeKey = BadgeKey,
            IsEnabled = IsEnabled,
            IsFallbackOther = IsFallbackOther,
            Extensions = IsFallbackOther ? [] : CategoryRule.ParseExtensions(ExtensionsText)
        };
    }
}
