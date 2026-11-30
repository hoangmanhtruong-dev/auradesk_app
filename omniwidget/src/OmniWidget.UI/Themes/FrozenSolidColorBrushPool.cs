using System.Collections.Concurrent;
using System.Windows.Media;

namespace OmniWidget.UI.Themes;

/// <summary>
/// Thread-safe frozen SolidColorBrush pool/cache to avoid redundant GDI/WPF allocations.
/// Brushes stored here are frozen (immutable) and can be safely shared across elements and threads.
/// </summary>
public static class FrozenSolidColorBrushPool
{
    private static readonly ConcurrentDictionary<Color, SolidColorBrush> Cache = new();

    /// <summary>
    /// Gets a frozen SolidColorBrush for the given Color.
    /// If not present, creates, freezes, and caches the brush.
    /// </summary>
    public static SolidColorBrush GetBrush(Color color)
    {
        return Cache.GetOrAdd(color, static c =>
        {
            var brush = new SolidColorBrush(c);
            brush.Freeze();
            return brush;
        });
    }

    /// <summary>
    /// Gets a frozen SolidColorBrush for the given ARGB components.
    /// </summary>
    public static SolidColorBrush GetBrush(byte a, byte r, byte g, byte b)
    {
        return GetBrush(Color.FromArgb(a, r, g, b));
    }

    /// <summary>
    /// Gets a frozen SolidColorBrush for the given RGB components with full opacity (A=255).
    /// </summary>
    public static SolidColorBrush GetBrush(byte r, byte g, byte b)
    {
        return GetBrush(Color.FromRgb(r, g, b));
    }

    /// <summary>
    /// Gets the current number of cached frozen brushes.
    /// </summary>
    public static int Count => Cache.Count;
}
