using OmniWidget.Core.Models;

namespace OmniWidget.Core.Snapping;

public record BentoSnapResult(
    WidgetPosition Position,
    bool IsSnappedToEdge,
    bool IsSnappedToWidget,
    string? SnappedWidgetId = null,
    bool CanFuse = false
);

public class BentoFusionGroup
{
    public string AnchorWidgetId { get; set; } = string.Empty;
    public HashSet<string> FusedWidgetIds { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, (double OffsetX, double OffsetY)> RelativeOffsets { get; } = new(StringComparer.OrdinalIgnoreCase);

    public bool IsFused => FusedWidgetIds.Count > 0;

    public void FuseWidget(string widgetId, double offsetX, double offsetY)
    {
        FusedWidgetIds.Add(widgetId);
        RelativeOffsets[widgetId] = (offsetX, offsetY);
    }

    public bool DetachWidget(string widgetId)
    {
        RelativeOffsets.Remove(widgetId);
        return FusedWidgetIds.Remove(widgetId);
    }

    public void DetachAll()
    {
        FusedWidgetIds.Clear();
        RelativeOffsets.Clear();
    }

    public Dictionary<string, (double TargetX, double TargetY)> CalculateFusedPositions(double anchorX, double anchorY)
    {
        var result = new Dictionary<string, (double, double)>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in FusedWidgetIds)
        {
            if (RelativeOffsets.TryGetValue(id, out var offset))
            {
                result[id] = (anchorX + offset.OffsetX, anchorY + offset.OffsetY);
            }
        }
        return result;
    }
}

public interface ISnappingEngine
{
    WidgetPosition CalculateSnappedPosition(
        double currentXDip, 
        double currentYDip, 
        double widthDip, 
        double heightDip, 
        IEnumerable<WidgetPosition> otherWidgets, 
        double screenWidthDip, 
        double screenHeightDip,
        double snapThresholdDip = 12.0,
        double workAreaLeftDip = 0.0,
        double workAreaTopDip = 0.0,
        double gridStepDip = 0.0
    );

    BentoSnapResult CalculateBentoSnappedPosition(
        string widgetId,
        double currentXDip,
        double currentYDip,
        double widthDip,
        double heightDip,
        IEnumerable<(string Id, WidgetPosition Position)> otherWidgets,
        double screenWidthDip,
        double screenHeightDip,
        double snapThresholdDip = 12.0,
        double workAreaLeftDip = 0.0,
        double workAreaTopDip = 0.0,
        double gridStepDip = 0.0
    );

    bool ShouldDetachFusion(double currentX, double currentY, double expectedX, double expectedY, double breakThresholdDip = 40.0);
}

public class SnappingEngine : ISnappingEngine
{
    public bool ShouldDetachFusion(double currentX, double currentY, double expectedX, double expectedY, double breakThresholdDip = 40.0)
    {
        double dx = currentX - expectedX;
        double dy = currentY - expectedY;
        return Math.Sqrt(dx * dx + dy * dy) > breakThresholdDip;
    }

    public BentoSnapResult CalculateBentoSnappedPosition(
        string widgetId,
        double currentXDip,
        double currentYDip,
        double widthDip,
        double heightDip,
        IEnumerable<(string Id, WidgetPosition Position)> otherWidgets,
        double screenWidthDip,
        double screenHeightDip,
        double snapThresholdDip = 12.0,
        double workAreaLeftDip = 0.0,
        double workAreaTopDip = 0.0,
        double gridStepDip = 0.0)
    {
        var otherList = otherWidgets.ToList();
        var rawPositions = otherList.Select(o => o.Position);
        var snapped = CalculateSnappedPosition(
            currentXDip,
            currentYDip,
            widthDip,
            heightDip,
            rawPositions,
            screenWidthDip,
            screenHeightDip,
            snapThresholdDip,
            workAreaLeftDip,
            workAreaTopDip,
            gridStepDip
        );

        bool isSnappedToEdge = (snapped.XDip == workAreaLeftDip) ||
                               (snapped.XDip == workAreaLeftDip + screenWidthDip - widthDip) ||
                               (snapped.YDip == workAreaTopDip) ||
                               (snapped.YDip == workAreaTopDip + screenHeightDip - heightDip);

        string? snappedWidgetId = null;
        bool isSnappedToWidget = false;

        foreach (var (otherId, otherPos) in otherList)
        {
            if (string.Equals(otherId, widgetId, StringComparison.OrdinalIgnoreCase))
                continue;

            // Check if snapped adjacent or aligned to this other widget
            bool adjacentX = Math.Abs(snapped.XDip - (otherPos.XDip + otherPos.WidthDip + 12)) < 0.5 ||
                             Math.Abs((snapped.XDip + widthDip + 12) - otherPos.XDip) < 0.5;
            bool alignedX = Math.Abs(snapped.XDip - otherPos.XDip) < 0.5 ||
                            Math.Abs((snapped.XDip + widthDip) - (otherPos.XDip + otherPos.WidthDip)) < 0.5;

            bool adjacentY = Math.Abs(snapped.YDip - (otherPos.YDip + otherPos.HeightDip + 12)) < 0.5 ||
                             Math.Abs((snapped.YDip + heightDip + 12) - otherPos.YDip) < 0.5;
            bool alignedY = Math.Abs(snapped.YDip - otherPos.YDip) < 0.5 ||
                            Math.Abs((snapped.YDip + heightDip) - (otherPos.YDip + otherPos.HeightDip)) < 0.5;

            bool overlapY = (snapped.YDip < otherPos.YDip + otherPos.HeightDip) && (snapped.YDip + heightDip > otherPos.YDip);
            bool overlapX = (snapped.XDip < otherPos.XDip + otherPos.WidthDip) && (snapped.XDip + widthDip > otherPos.XDip);

            // Bento Fusion requires adjacent edge or corner contact, never coincident/overlapping intersection
            bool isAdjacentEdge = (adjacentX && (alignedY || overlapY)) ||
                                  (adjacentY && (alignedX || overlapX)) ||
                                  (adjacentX && adjacentY);

            if (isAdjacentEdge && !(overlapX && overlapY))
            {
                snappedWidgetId = otherId;
                isSnappedToWidget = true;
                break;
            }
        }

        bool canFuse = isSnappedToWidget && snappedWidgetId != null;

        return new BentoSnapResult(
            snapped,
            isSnappedToEdge,
            isSnappedToWidget,
            snappedWidgetId,
            canFuse
        );
    }
    public WidgetPosition CalculateSnappedPosition(
        double currentXDip, 
        double currentYDip, 
        double widthDip, 
        double heightDip, 
        IEnumerable<WidgetPosition> otherWidgets, 
        double screenWidthDip, 
        double screenHeightDip,
        double snapThresholdDip = 12.0,
        double workAreaLeftDip = 0.0,
        double workAreaTopDip = 0.0,
        double gridStepDip = 0.0)
    {
        double snappedX = currentXDip;
        double snappedY = currentYDip;

        double workAreaRightDip = workAreaLeftDip + screenWidthDip;
        double workAreaBottomDip = workAreaTopDip + screenHeightDip;

        bool xSnapped = false;
        bool ySnapped = false;

        // 1. Snap vào mép màn hình bên trái
        if (Math.Abs(currentXDip - workAreaLeftDip) <= snapThresholdDip)
        {
            snappedX = workAreaLeftDip;
            xSnapped = true;
        }
        // 2. Snap vào mép màn hình bên phải
        else if (Math.Abs(workAreaRightDip - (currentXDip + widthDip)) <= snapThresholdDip)
        {
            snappedX = workAreaRightDip - widthDip;
            xSnapped = true;
        }

        // 3. Snap vào mép màn hình phía trên
        if (Math.Abs(currentYDip - workAreaTopDip) <= snapThresholdDip)
        {
            snappedY = workAreaTopDip;
            ySnapped = true;
        }
        // 4. Snap vào mép màn hình phía dưới
        else if (Math.Abs(workAreaBottomDip - (currentYDip + heightDip)) <= snapThresholdDip)
        {
            snappedY = workAreaBottomDip - heightDip;
            ySnapped = true;
        }

        // 5. Snap vào các widget khác (Adjacent 12 DIPs gap & Edge Alignment)
        foreach (var other in otherWidgets)
        {
            if (!xSnapped)
            {
                // Căn lề trái bằng lề phải của widget khác (Grid Gap = 12 DIPs)
                if (Math.Abs(currentXDip - (other.XDip + other.WidthDip + 12)) <= snapThresholdDip)
                {
                    snappedX = other.XDip + other.WidthDip + 12;
                    xSnapped = true;
                }
                // Căn lề phải bằng lề trái của widget khác (Grid Gap = 12 DIPs)
                else if (Math.Abs((currentXDip + widthDip + 12) - other.XDip) <= snapThresholdDip)
                {
                    snappedX = other.XDip - widthDip - 12;
                    xSnapped = true;
                }
                // Căn lề trái thẳng hàng với lề trái của widget khác (Cùng cột)
                else if (Math.Abs(currentXDip - other.XDip) <= snapThresholdDip)
                {
                    snappedX = other.XDip;
                    xSnapped = true;
                }
                // Căn lề phải thẳng hàng với lề phải của widget khác
                else if (Math.Abs((currentXDip + widthDip) - (other.XDip + other.WidthDip)) <= snapThresholdDip)
                {
                    snappedX = other.XDip + other.WidthDip - widthDip;
                    xSnapped = true;
                }
            }

            if (!ySnapped)
            {
                // Căn lề đỉnh bằng lề đáy của widget khác (Grid Gap = 12 DIPs)
                if (Math.Abs(currentYDip - (other.YDip + other.HeightDip + 12)) <= snapThresholdDip)
                {
                    snappedY = other.YDip + other.HeightDip + 12;
                    ySnapped = true;
                }
                // Căn lề đáy bằng lề đỉnh của widget khác (Grid Gap = 12 DIPs)
                else if (Math.Abs((currentYDip + heightDip + 12) - other.YDip) <= snapThresholdDip)
                {
                    snappedY = other.YDip - heightDip - 12;
                    ySnapped = true;
                }
                // Căn lề đỉnh thẳng hàng với lề đỉnh của widget khác (Cùng hàng)
                else if (Math.Abs(currentYDip - other.YDip) <= snapThresholdDip)
                {
                    snappedY = other.YDip;
                    ySnapped = true;
                }
                // Căn lề đáy thẳng hàng với lề đáy của widget khác
                else if (Math.Abs((currentYDip + heightDip) - (other.YDip + other.HeightDip)) <= snapThresholdDip)
                {
                    snappedY = other.YDip + other.HeightDip - heightDip;
                    ySnapped = true;
                }
            }
        }

        // 6. Snap vào lưới Grid 12 DIPs (khi chưa bị hút bởi mép màn hình hay widget khác)
        if (gridStepDip > 0.0)
        {
            if (!xSnapped)
            {
                double nearestGridX = workAreaLeftDip + Math.Round((currentXDip - workAreaLeftDip) / gridStepDip) * gridStepDip;
                if (Math.Abs(currentXDip - nearestGridX) <= snapThresholdDip)
                {
                    snappedX = nearestGridX;
                }
            }

            if (!ySnapped)
            {
                double nearestGridY = workAreaTopDip + Math.Round((currentYDip - workAreaTopDip) / gridStepDip) * gridStepDip;
                if (Math.Abs(currentYDip - nearestGridY) <= snapThresholdDip)
                {
                    snappedY = nearestGridY;
                }
            }
        }

        return new WidgetPosition(snappedX, snappedY, widthDip, heightDip);
    }
}
