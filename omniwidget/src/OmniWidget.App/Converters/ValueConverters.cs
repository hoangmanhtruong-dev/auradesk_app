using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using OmniWidget.UI.Themes;
using WpfBrush = System.Windows.Media.Brush;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfColor = System.Windows.Media.Color;

namespace OmniWidget.App.Converters;

internal static class ConverterBrushCache
{
    private const int MaxCacheSize = 256;
    private static readonly ConcurrentDictionary<string, WpfBrush> ParsedBrushCache = new(StringComparer.OrdinalIgnoreCase);

    public static WpfBrush GetOrCreateBrush(string colorSpec)
    {
        if (string.IsNullOrWhiteSpace(colorSpec))
        {
            return WpfBrushes.Transparent;
        }

        string trimmed = colorSpec.Trim();
        if (ParsedBrushCache.TryGetValue(trimmed, out var cached))
        {
            return cached;
        }

        try
        {
            var parsed = System.Windows.Media.ColorConverter.ConvertFromString(trimmed);
            if (parsed is WpfColor c)
            {
                var brush = FrozenSolidColorBrushPool.GetBrush(c);
                if (ParsedBrushCache.Count < MaxCacheSize)
                {
                    ParsedBrushCache.TryAdd(trimmed, brush);
                }
                return brush;
            }
        }
        catch
        {
            // Fallback for named brush strings not parsed by ColorConverter or system brush formats
            try
            {
                var converted = new BrushConverter().ConvertFromString(trimmed);
                if (converted is SolidColorBrush scb)
                {
                    var brush = FrozenSolidColorBrushPool.GetBrush(scb.Color);
                    if (ParsedBrushCache.Count < MaxCacheSize)
                    {
                        ParsedBrushCache.TryAdd(trimmed, brush);
                    }
                    return brush;
                }
                else if (converted is WpfBrush b)
                {
                    if (b.CanFreeze) b.Freeze();
                    if (ParsedBrushCache.Count < MaxCacheSize)
                    {
                        ParsedBrushCache.TryAdd(trimmed, b);
                    }
                    return b;
                }
            }
            catch
            {
            }
        }

        return WpfBrushes.Transparent;
    }
}

public class EqualityToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value == null && parameter == null) return Visibility.Visible;
        if (value == null || parameter == null) return Visibility.Collapsed;

        bool equals = string.Equals(value.ToString(), parameter.ToString(), StringComparison.OrdinalIgnoreCase);
        return equals ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class InverseBooleanToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool b = value is true;
        return b ? Visibility.Collapsed : Visibility.Visible;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class EqualityToBrushConverter : IValueConverter
{
    private static readonly WpfBrush HighlightBrush = FrozenSolidColorBrushPool.GetBrush(40, 0, 120, 215);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value == null || parameter == null) return WpfBrushes.Transparent;
        bool equals = string.Equals(value.ToString(), parameter.ToString(), StringComparison.OrdinalIgnoreCase);
        return equals ? HighlightBrush : WpfBrushes.Transparent;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class BooleanToBrushConverter : IValueConverter
{
    private static readonly WpfBrush DefaultTrueBrush = FrozenSolidColorBrushPool.GetBrush(0, 230, 118);
    private static readonly WpfBrush DefaultFalseBrush = FrozenSolidColorBrushPool.GetBrush(90, 95, 115);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool b = value is true;
        if (parameter is string paramStr && paramStr.Contains('|'))
        {
            var parts = paramStr.Split('|');
            string colorHex = b ? parts[0] : parts[1];
            return ConverterBrushCache.GetOrCreateBrush(colorHex);
        }
        return b ? DefaultTrueBrush : DefaultFalseBrush;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class BooleanToStringConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool b = value is true;
        if (parameter != null)
        {
            var parts = parameter.ToString()!.Split('|');
            if (parts.Length >= 2)
            {
                return b ? parts[0] : parts[1];
            }
            if (parts.Length == 1)
            {
                return b ? parts[0] : string.Empty;
            }
        }
        return b ? bool.TrueString : bool.FalseString;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class EqualityToCustomBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value == null || parameter == null) return WpfBrushes.Transparent;
        string paramStr = parameter.ToString()!;
        var parts = paramStr.Split('#');
        if (parts.Length >= 2)
        {
            string matchVal = parts[0].Trim();
            string matchHex = "#" + parts[1].Trim();
            string unmatchHex = parts.Length >= 3 ? "#" + parts[2].Trim() : "#00000000";
            bool equals = string.Equals(value.ToString(), matchVal, StringComparison.OrdinalIgnoreCase);
            string hex = equals ? matchHex : unmatchHex;
            return ConverterBrushCache.GetOrCreateBrush(hex);
        }
        return WpfBrushes.Transparent;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class GreaterThanZeroToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is int count && count > 0) return Visibility.Visible;
        return Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
