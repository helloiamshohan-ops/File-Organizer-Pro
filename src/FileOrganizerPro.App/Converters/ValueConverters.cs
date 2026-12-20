using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using FileOrganizerPro.Core.Models;
using Application = System.Windows.Application;

namespace FileOrganizerPro.App.Converters;

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var flag = value is true;
        if (string.Equals(parameter as string, "Invert", StringComparison.OrdinalIgnoreCase))
        {
            flag = !flag;
        }

        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var visible = value is Visibility.Visible;
        if (string.Equals(parameter as string, "Invert", StringComparison.OrdinalIgnoreCase))
        {
            visible = !visible;
        }

        return visible;
    }
}

public sealed class StringToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var hasText = !string.IsNullOrWhiteSpace(value as string);
        if (string.Equals(parameter as string, "Invert", StringComparison.OrdinalIgnoreCase))
        {
            hasText = !hasText;
        }

        return hasText ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class PositiveIntToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var count = value switch
        {
            int i => i,
            long l => l,
            _ => 0
        };

        var positive = count > 0;
        if (string.Equals(parameter as string, "Invert", StringComparison.OrdinalIgnoreCase))
        {
            positive = !positive;
        }

        return positive ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class EnumToBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is null || parameter is null)
        {
            return false;
        }

        return string.Equals(value.ToString(), parameter.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not true || parameter is null)
        {
            return Binding.DoNothing;
        }

        var targetEnumType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        return Enum.Parse(targetEnumType, parameter.ToString()!, ignoreCase: true);
    }
}

public sealed class EnumToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is null || parameter is null)
        {
            return Visibility.Collapsed;
        }

        var matches = string.Equals(value.ToString(), parameter.ToString(), StringComparison.OrdinalIgnoreCase);
        return matches ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class CategoryBadgeBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var key = (value as string)?.Trim() ?? "Other";
        var isForeground = string.Equals(parameter as string, "Foreground", StringComparison.OrdinalIgnoreCase);
        var suffix = isForeground ? "TextBrush" : "BgBrush";

        var normalizedKey = key switch
        {
            "Images" or "Videos" or "Documents" or "Music" or "Archives" or "Code" or "Installers"
            or "Design" or "Fonts" or "Email" or "VirtualMachines" => key,
            _ => "Other"
        };

        var resourceKey = $"Badge{normalizedKey}{suffix}";
        if (Application.Current?.TryFindResource(resourceKey) is Brush foundBrush)
        {
            return foundBrush;
        }

        return isForeground ? Brushes.SlateGray : Brushes.WhiteSmoke;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class OutcomeBadgeBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var isForeground = string.Equals(parameter as string, "Foreground", StringComparison.OrdinalIgnoreCase);
        var suffix = isForeground ? "TextBrush" : "BgBrush";

        var tone = value switch
        {
            ExecutionOutcomeStatus.Succeeded => "Success",
            ExecutionOutcomeStatus.Failed => "Danger",
            ExecutionOutcomeStatus.Cancelled => "Warning",
            ExecutionOutcomeStatus.Skipped => "Neutral",
            PlannedActionType.ReplaceAndMove or PlannedActionType.ReplaceAndCopy => "Danger",
            PlannedActionType.RenameAndMove or PlannedActionType.RenameAndCopy => "Warning",
            PlannedActionType.Move or PlannedActionType.Copy => "Success",
            _ => "Neutral"
        };

        var resourceKey = $"Status{tone}{suffix}";
        if (Application.Current?.TryFindResource(resourceKey) is Brush foundBrush)
        {
            return foundBrush;
        }

        return isForeground ? Brushes.DarkSlateGray : Brushes.Gainsboro;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}


public sealed class EqualityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is null || parameter is null)
        {
            return false;
        }

        if (value is IConvertible && parameter is string parameterText)
        {
            try
            {
                var converted = System.Convert.ChangeType(parameterText, value.GetType(), culture);
                return value.Equals(converted);
            }
            catch
            {
                return false;
            }
        }

        return string.Equals(value.ToString(), parameter.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}
