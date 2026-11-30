namespace OmniWidget.Core.Models;

[Flags]
public enum WidgetSize
{
    None = 0,
    Small = 1 << 0,         // 80 x 80 DIPs (1x1)
    Medium = 1 << 1,        // 172 x 80 DIPs (2x1)
    MediumSquare = 1 << 2,  // 172 x 172 DIPs (2x2)
    WideBanner = 1 << 3,    // 356 x 80 DIPs (4x1)
    Large = 1 << 4          // 356 x 172 DIPs (4x2)
}

public static class WidgetSizeExtensions
{
    public static (double WidthDip, double HeightDip) GetDimensions(this WidgetSize size) => size switch
    {
        WidgetSize.Small => (80, 80),
        WidgetSize.Medium => (172, 80),
        WidgetSize.MediumSquare => (172, 172),
        WidgetSize.WideBanner => (356, 80),
        WidgetSize.Large => (356, 172),
        _ => (80, 80)
    };
}

public record WidgetPosition(double XDip, double YDip, double WidthDip, double HeightDip);

public interface IWidgetDefinition
{
    string Id { get; }
    string PackId { get; }
    string DisplayName { get; }
    string Description { get; }
    WidgetSize DefaultSize { get; }
    WidgetSize SupportedSizes { get; }
    Type ViewType { get; }
    Type ViewModelType { get; }
    bool RequiresNetwork { get; }
}

public interface IWidgetPack
{
    string PackId { get; }
    string DisplayName { get; }
    string Description { get; }
    bool IsFree { get; }
    string StoreAddOnId { get; }
    IReadOnlyList<IWidgetDefinition> Widgets { get; }
}
