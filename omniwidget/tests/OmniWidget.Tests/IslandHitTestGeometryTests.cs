using OmniWidget.App.Island.Models;
using OmniWidget.App.Island.Windowing;
using Xunit;

namespace OmniWidget.Tests;

public class IslandHitTestGeometryTests
{
    private const double HostW = 432.0;
    private const double HostH = 160.0;

    [Fact]
    public void CompactState_CenteredRectangle_Rules()
    {
        // Compact interactive x [126, 306), y [0, 36)
        // Inside top-left
        Assert.True(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Compact, 126.0, 0.0, HostW, HostH));
        // Inside center
        Assert.True(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Compact, 216.0, 18.0, HostW, HostH));
        // Inside near bottom-right
        Assert.True(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Compact, 305.999, 35.999, HostW, HostH));

        // Edges (half-open: right and bottom excluded)
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Compact, 306.0, 18.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Compact, 216.0, 36.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Compact, 306.0, 36.0, HostW, HostH));

        // Transparent host areas around Compact surface
        // Left transparent host area [0, 126)
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Compact, 0.0, 10.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Compact, 125.99, 10.0, HostW, HostH));
        // Right transparent host area [306, 432)
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Compact, 306.01, 10.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Compact, 431.0, 10.0, HostW, HostH));
        // Bottom transparent host area (y >= 36)
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Compact, 216.0, 36.1, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Compact, 216.0, 100.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Compact, 216.0, 159.0, HostW, HostH));
    }

    [Fact]
    public void HoverState_CenteredRectangle_Rules()
    {
        // Hover interactive x [113, 319), y [0, 42)
        // Inside top-left
        Assert.True(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Hover, 113.0, 0.0, HostW, HostH));
        // Inside center
        Assert.True(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Hover, 216.0, 21.0, HostW, HostH));
        // Inside near bottom-right
        Assert.True(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Hover, 318.999, 41.999, HostW, HostH));

        // Edges (half-open: right and bottom excluded)
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Hover, 319.0, 21.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Hover, 216.0, 42.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Hover, 319.0, 42.0, HostW, HostH));

        // Transparent host areas around Hover surface
        // Left transparent host area [0, 113)
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Hover, 0.0, 20.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Hover, 112.99, 20.0, HostW, HostH));
        // Right transparent host area [319, 432)
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Hover, 319.01, 20.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Hover, 430.0, 20.0, HostW, HostH));
        // Bottom transparent host area (y >= 42)
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Hover, 216.0, 42.01, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Hover, 216.0, 100.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Hover, 216.0, 159.0, HostW, HostH));
    }

    [Fact]
    public void ExpandedState_CenteredRectangle_Rules()
    {
        // Expanded interactive x [26, 406), y [0, 160)
        // Inside top-left
        Assert.True(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Expanded, 26.0, 0.0, HostW, HostH));
        // Inside center
        Assert.True(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Expanded, 216.0, 80.0, HostW, HostH));
        // Inside near bottom-right
        Assert.True(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Expanded, 405.999, 159.999, HostW, HostH));

        // Edges (half-open: right and bottom excluded)
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Expanded, 406.0, 80.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Expanded, 216.0, 160.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Expanded, 406.0, 160.0, HostW, HostH));

        // Transparent host areas around Expanded surface
        // Left transparent host area [0, 26)
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Expanded, 0.0, 80.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Expanded, 25.99, 80.0, HostW, HostH));
        // Right transparent host area [406, 432)
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Expanded, 406.01, 80.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Expanded, 431.0, 80.0, HostW, HostH));
    }

    [Theory]
    [InlineData(IslandDisplayState.Compact)]
    [InlineData(IslandDisplayState.Hover)]
    [InlineData(IslandDisplayState.Expanded)]
    [InlineData(IslandDisplayState.Split)]
    public void ExactHostEdgesAndOutside_ReturnFalse(IslandDisplayState state)
    {
        // Cạnh phải chính xác của host (x == HostW)
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(state, HostW, 10.0, HostW, HostH));

        // Cạnh dưới chính xác của host (y == HostH)
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(state, 10.0, HostH, HostW, HostH));

        // Góc dưới cùng bên phải chính xác của host
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(state, HostW, HostH, HostW, HostH));

        // Bên ngoài cửa sổ
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(state, HostW + 10.0, 10.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(state, 10.0, HostH + 10.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(state, -1.0, 10.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(state, 10.0, -1.0, HostW, HostH));
    }

    [Theory]
    [InlineData(double.NaN, 10.0, 432.0, 160.0)]
    [InlineData(10.0, double.NaN, 432.0, 160.0)]
    [InlineData(double.PositiveInfinity, 10.0, 432.0, 160.0)]
    [InlineData(10.0, double.NegativeInfinity, 432.0, 160.0)]
    [InlineData(10.0, 10.0, double.NaN, 160.0)]
    [InlineData(10.0, 10.0, 432.0, double.NaN)]
    [InlineData(10.0, 10.0, double.PositiveInfinity, 160.0)]
    [InlineData(10.0, 10.0, 0.0, 160.0)]
    [InlineData(10.0, 10.0, 432.0, -10.0)]
    public void InvalidValues_ReturnFalse(double x, double y, double width, double height)
    {
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Split, x, y, width, height));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Compact, x, y, width, height));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Hover, x, y, width, height));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Expanded, x, y, width, height));
    }

    [Fact]
    public void SplitState_MainSurface_IsInteractive()
    {
        // Split main x [0, 360), y [0, 160)
        // Góc trên bên trái
        Assert.True(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Split, 0.0, 0.0, HostW, HostH));

        // Điểm giữa main surface
        Assert.True(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Split, 180.0, 80.0, HostW, HostH));

        // Cận biên trên và dưới của main surface [0, 360) x [0, 160)
        Assert.True(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Split, 359.99, 159.99, HostW, HostH));

        // Cạnh phải chính xác của main surface (x == 360)
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Split, 360.0, 80.0, HostW, HostH));

        // Cạnh dưới chính xác của main surface (y == 160)
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Split, 180.0, 160.0, HostW, HostH));
    }

    [Fact]
    public void SplitState_Gap_ReturnsFalse()
    {
        // Gap là [360, 372)
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Split, 360.0, 30.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Split, 366.0, 30.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Split, 371.99, 30.0, HostW, HostH));
    }

    [Fact]
    public void SplitState_DetachedBubble_IsInteractive()
    {
        // Bubble là [372, 432) x [0, 60)
        // Góc trên bên trái bubble
        Assert.True(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Split, 372.0, 0.0, HostW, HostH));

        // Tâm bubble
        Assert.True(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Split, 402.0, 30.0, HostW, HostH));

        // Cận biên góc dưới bên phải bubble
        Assert.True(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Split, 431.99, 59.99, HostW, HostH));

        // Cạnh dưới bubble chính xác (y == 60)
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Split, 400.0, 60.0, HostW, HostH));

        // Cạnh phải bubble chính xác (x == 432)
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Split, 432.0, 30.0, HostW, HostH));
    }

    [Fact]
    public void SplitState_TransparentAreaBelowBubble_ReturnsFalse()
    {
        // Vùng bên dưới bubble: X thuộc [372, 432), Y >= 60
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Split, 372.0, 60.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Split, 400.0, 100.0, HostW, HostH));
        Assert.False(IslandHitTestGeometry.IsInteractivePoint(IslandDisplayState.Split, 431.9, 159.9, HostW, HostH));
    }
}
