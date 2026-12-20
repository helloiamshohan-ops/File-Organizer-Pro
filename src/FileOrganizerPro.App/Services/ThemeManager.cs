using System.IO.Packaging;
using System.Windows;
using FileOrganizerPro.Core.Models;
using Application = System.Windows.Application;

namespace FileOrganizerPro.App.Services;

public static class ThemeManager
{
    static ThemeManager()
    {
        _ = PackUriHelper.UriSchemePack;
    }

    private static readonly Uri LightThemeUri =
        new("pack://application:,,,/FileOrganizerPro;component/Themes/LightTheme.xaml", UriKind.Absolute);

    private static readonly Uri DarkThemeUri =
        new("pack://application:,,,/FileOrganizerPro;component/Themes/DarkTheme.xaml", UriKind.Absolute);

    public static AppTheme CurrentTheme { get; private set; } = AppTheme.Light;

    public static void ApplyTheme(AppTheme theme, ResourceDictionary? targetResources = null)
    {
        CurrentTheme = theme;
        var root = targetResources ?? Application.Current?.Resources;
        if (root is null)
        {
            return;
        }

        var targetUri = theme == AppTheme.Dark ? DarkThemeUri : LightThemeUri;
        var newThemeDict = new ResourceDictionary { Source = targetUri };

        var existingIndex = -1;
        for (var i = 0; i < root.MergedDictionaries.Count; i++)
        {
            var source = root.MergedDictionaries[i].Source?.OriginalString ?? string.Empty;
            if (source.Contains("LightTheme.xaml", StringComparison.OrdinalIgnoreCase) ||
                source.Contains("DarkTheme.xaml", StringComparison.OrdinalIgnoreCase))
            {
                existingIndex = i;
                break;
            }
        }

        if (existingIndex >= 0)
        {
            root.MergedDictionaries[existingIndex] = newThemeDict;
        }
        else
        {
            root.MergedDictionaries.Insert(0, newThemeDict);
        }
    }
}
