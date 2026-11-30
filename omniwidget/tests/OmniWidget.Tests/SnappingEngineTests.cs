using OmniWidget.Core.Models;
using OmniWidget.Core.Snapping;
using Xunit;

namespace OmniWidget.Tests;

public class SnappingEngineTests
{
    private readonly ISnappingEngine _engine = new SnappingEngine();

    [Fact]
    public void CalculateSnappedPosition_SnapsToLeftScreenEdge_WhenWithinThreshold()
    {
        // Act: X = 8 (within 12 DIPs threshold)
        var result = _engine.CalculateSnappedPosition(
            currentXDip: 8.0,
            currentYDip: 100.0,
            widthDip: 172.0,
            heightDip: 80.0,
            otherWidgets: Enumerable.Empty<WidgetPosition>(),
            screenWidthDip: 1920.0,
            screenHeightDip: 1080.0,
            snapThresholdDip: 12.0
        );

        // Assert: snaps to 0
        Assert.Equal(0.0, result.XDip);
        Assert.Equal(100.0, result.YDip);
    }

    [Fact]
    public void CalculateSnappedPosition_SnapsToRightScreenEdge_WhenWithinThreshold()
    {
        // Act: screenWidth = 1920, width = 172 => right edge is at 1920 - 172 = 1748
        // currentX = 1742 (distance = 6 DIPs <= 12)
        var result = _engine.CalculateSnappedPosition(
            currentXDip: 1742.0,
            currentYDip: 100.0,
            widthDip: 172.0,
            heightDip: 80.0,
            otherWidgets: Enumerable.Empty<WidgetPosition>(),
            screenWidthDip: 1920.0,
            screenHeightDip: 1080.0,
            snapThresholdDip: 12.0
        );

        // Assert: snaps to 1748
        Assert.Equal(1748.0, result.XDip);
        Assert.Equal(100.0, result.YDip);
    }

    [Fact]
    public void CalculateSnappedPosition_SnapsToTopScreenEdge_WhenWithinThreshold()
    {
        // Act: Y = 5 (within 12 DIPs threshold)
        var result = _engine.CalculateSnappedPosition(
            currentXDip: 200.0,
            currentYDip: 5.0,
            widthDip: 172.0,
            heightDip: 80.0,
            otherWidgets: Enumerable.Empty<WidgetPosition>(),
            screenWidthDip: 1920.0,
            screenHeightDip: 1080.0,
            snapThresholdDip: 12.0
        );

        // Assert: snaps to 0
        Assert.Equal(200.0, result.XDip);
        Assert.Equal(0.0, result.YDip);
    }

    [Fact]
    public void CalculateSnappedPosition_SnapsToBottomScreenEdge_WhenWithinThreshold()
    {
        // Act: screenHeight = 1080, height = 80 => bottom edge at 1000
        // currentY = 995 (distance = 5 DIPs <= 12)
        var result = _engine.CalculateSnappedPosition(
            currentXDip: 200.0,
            currentYDip: 995.0,
            widthDip: 172.0,
            heightDip: 80.0,
            otherWidgets: Enumerable.Empty<WidgetPosition>(),
            screenWidthDip: 1920.0,
            screenHeightDip: 1080.0,
            snapThresholdDip: 12.0
        );

        // Assert: snaps to 1000
        Assert.Equal(200.0, result.XDip);
        Assert.Equal(1000.0, result.YDip);
    }

    [Fact]
    public void CalculateSnappedPosition_SnapsToOtherWidgetRightEdge_With12DipGap()
    {
        // Other widget at (60, 60), size 172x80.
        // Other right edge + 12 gap = 60 + 172 + 12 = 244.
        // Current widget at X = 240 (distance = 4 DIPs <= 12)
        var other = new WidgetPosition(60.0, 60.0, 172.0, 80.0);

        var result = _engine.CalculateSnappedPosition(
            currentXDip: 240.0,
            currentYDip: 60.0,
            widthDip: 80.0,
            heightDip: 80.0,
            otherWidgets: new[] { other },
            screenWidthDip: 1920.0,
            screenHeightDip: 1080.0,
            snapThresholdDip: 12.0
        );

        // Assert: snapped to 244
        Assert.Equal(244.0, result.XDip);
        Assert.Equal(60.0, result.YDip);
    }

    [Fact]
    public void CalculateSnappedPosition_SnapsToOtherWidgetBottomEdge_With12DipGap()
    {
        // Other widget at (60, 60), size 172x80.
        // Other bottom edge + 12 gap = 60 + 80 + 12 = 152.
        // Current widget at Y = 155 (distance = 3 DIPs <= 12)
        var other = new WidgetPosition(60.0, 60.0, 172.0, 80.0);

        var result = _engine.CalculateSnappedPosition(
            currentXDip: 60.0,
            currentYDip: 155.0,
            widthDip: 172.0,
            heightDip: 80.0,
            otherWidgets: new[] { other },
            screenWidthDip: 1920.0,
            screenHeightDip: 1080.0,
            snapThresholdDip: 12.0
        );

        // Assert: snapped to 152
        Assert.Equal(60.0, result.XDip);
        Assert.Equal(152.0, result.YDip);
    }

    [Fact]
    public void CalculateSnappedPosition_DoesNotSnap_WhenBeyondThreshold()
    {
        // X = 50 (far from 0 and screen edges and other widgets)
        var result = _engine.CalculateSnappedPosition(
            currentXDip: 50.0,
            currentYDip: 50.0,
            widthDip: 80.0,
            heightDip: 80.0,
            otherWidgets: Enumerable.Empty<WidgetPosition>(),
            screenWidthDip: 1920.0,
            screenHeightDip: 1080.0,
            snapThresholdDip: 12.0
        );

        // Assert: remains 50, 50
        Assert.Equal(50.0, result.XDip);
        Assert.Equal(50.0, result.YDip);
    }

    [Fact]
    public void CalculateSnappedPosition_SnapsToGrid_WhenGridStepProvided()
    {
        // Act: X = 50, nearest 12 DIPs grid line is 48 (Math.Abs(50 - 48) = 2 <= 12)
        // Y = 98, nearest 12 DIPs grid line is 96 (Math.Abs(98 - 96) = 2 <= 12)
        var result = _engine.CalculateSnappedPosition(
            currentXDip: 50.0,
            currentYDip: 98.0,
            widthDip: 80.0,
            heightDip: 80.0,
            otherWidgets: Enumerable.Empty<WidgetPosition>(),
            screenWidthDip: 1920.0,
            screenHeightDip: 1080.0,
            snapThresholdDip: 12.0,
            workAreaLeftDip: 0.0,
            workAreaTopDip: 0.0,
            gridStepDip: 12.0
        );

        Assert.Equal(48.0, result.XDip);
        Assert.Equal(96.0, result.YDip);
    }

    [Fact]
    public void CalculateSnappedPosition_AlignsLeftEdgeWithOtherWidget()
    {
        // Other widget at (60, 60), size 172x80
        // Current widget at X = 65 (within 12 DIPs of other's Left edge = 60)
        var other = new WidgetPosition(60.0, 60.0, 172.0, 80.0);

        var result = _engine.CalculateSnappedPosition(
            currentXDip: 65.0,
            currentYDip: 200.0,
            widthDip: 172.0,
            heightDip: 172.0,
            otherWidgets: new[] { other },
            screenWidthDip: 1920.0,
            screenHeightDip: 1080.0,
            snapThresholdDip: 12.0
        );

        Assert.Equal(60.0, result.XDip);
        Assert.Equal(200.0, result.YDip);
    }

    [Fact]
    public void CalculateSnappedPosition_AlignsTopEdgeWithOtherWidget()
    {
        // Other widget at (60, 100), size 172x80
        // Current widget at Y = 96 (within 12 DIPs of other's Top edge = 100)
        var other = new WidgetPosition(60.0, 100.0, 172.0, 80.0);

        var result = _engine.CalculateSnappedPosition(
            currentXDip: 300.0,
            currentYDip: 96.0,
            widthDip: 80.0,
            heightDip: 80.0,
            otherWidgets: new[] { other },
            screenWidthDip: 1920.0,
            screenHeightDip: 1080.0,
            snapThresholdDip: 12.0
        );

        Assert.Equal(300.0, result.XDip);
        Assert.Equal(100.0, result.YDip);
    }

    [Fact]
    public void CalculateSnappedPosition_SnapsToWorkAreaBounds_WithOffset()
    {
        // Secondary monitor or monitor with taskbar on top:
        // workAreaLeft = 1920, workAreaTop = 40, width = 1920, height = 1040
        var result = _engine.CalculateSnappedPosition(
            currentXDip: 1925.0, // distance to left edge 1920 is 5 <= 12
            currentYDip: 46.0,   // distance to top edge 40 is 6 <= 12
            widthDip: 172.0,
            heightDip: 80.0,
            otherWidgets: Enumerable.Empty<WidgetPosition>(),
            screenWidthDip: 1920.0,
            screenHeightDip: 1040.0,
            snapThresholdDip: 12.0,
            workAreaLeftDip: 1920.0,
            workAreaTopDip: 40.0
        );

        Assert.Equal(1920.0, result.XDip);
        Assert.Equal(40.0, result.YDip);
    }
}
