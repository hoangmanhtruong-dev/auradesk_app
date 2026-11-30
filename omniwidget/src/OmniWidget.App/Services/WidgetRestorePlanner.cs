using System;
using System.Collections.Generic;
using System.Linq;
using OmniWidget.Core.Storage;

namespace OmniWidget.App.Services;

/// <summary>
/// Pure, deterministic planner and configuration helper for widget startup restore and visibility transitions.
/// Contains no Win32 or WPF window dependencies for reliable testing.
/// </summary>
public static class WidgetRestorePlanner
{
    /// <summary>
    /// The four supported desktop widgets in deterministic startup restore order:
    /// 1. Digital Clock (Base Pack)
    /// 2. Lunar Calendar (Study & Local Pack)
    /// 3. Deadline Countdown (Study & Local Pack)
    /// 4. Student Schedule (Study & Local Pack)
    /// </summary>
    public static readonly IReadOnlyList<string> SupportedWidgetIds = new[]
    {
        "omniwidget.base.clock",
        "omniwidget.studylocal.lunarcalendar",
        "omniwidget.studylocal.deadline",
        "omniwidget.studylocal.schedule",
        "omniwidget.base.standbyclockxl",
        "omniwidget.base.standbycalendar",
        "omniwidget.base.worldclocktrio",
        "omniwidget.base.systemmonitor",
        "omniwidget.base.notes",
        "omniwidget.productivity.appdock",
        "omniwidget.pcmaster.controlcenter",
        "omniwidget.pcmaster.audiohub",
        "omniwidget.pcmaster.music"
    };

    /// <summary>
    /// Checks whether the specified widget ID is one of the four supported desktop widgets.
    /// </summary>
    public static bool IsSupported(string widgetId) =>
        SupportedWidgetIds.Contains(widgetId);

    /// <summary>
    /// Inspects stored layouts, filters to the four supported IDs with IsVisible=true,
    /// and retains deterministic supported order.
    /// Returns an empty list if layouts is null or empty (first install).
    /// </summary>
    public static IReadOnlyList<string> PlanRestore(IReadOnlyDictionary<string, WidgetLayoutConfig>? storedLayouts)
    {
        if (storedLayouts == null || storedLayouts.Count == 0)
        {
            return Array.Empty<string>();
        }

        var result = new List<string>();
        foreach (var id in SupportedWidgetIds)
        {
            if (storedLayouts.TryGetValue(id, out var config) && config.IsVisible)
            {
                result.Add(id);
            }
        }
        return result;
    }

    /// <summary>
    /// Inspects stored layouts, filters to the four supported IDs with IsVisible=true,
    /// excludes widgets that are already open, and retains deterministic supported order.
    /// </summary>
    public static IReadOnlyList<string> PlanRestore(
        IReadOnlyDictionary<string, WidgetLayoutConfig>? storedLayouts,
        Func<string, bool> isAlreadyOpen)
    {
        if (storedLayouts == null || storedLayouts.Count == 0)
        {
            return Array.Empty<string>();
        }

        var result = new List<string>();
        foreach (var id in SupportedWidgetIds)
        {
            if (!isAlreadyOpen(id) && storedLayouts.TryGetValue(id, out var config) && config.IsVisible)
            {
                result.Add(id);
            }
        }
        return result;
    }

    /// <summary>
    /// Updates visibility while strictly preserving all other existing layout attributes (position, size, monitor, ghost).
    /// If existing is null, falls back to the specified default layout values.
    /// </summary>
    public static WidgetLayoutConfig SetVisibility(
        WidgetLayoutConfig? existing,
        string widgetId,
        bool isVisible,
        double fallbackLeft = 60,
        double fallbackTop = 60,
        double fallbackWidth = 172,
        double fallbackHeight = 80,
        string fallbackMonitor = @"\\.\DISPLAY1",
        bool fallbackGhost = false)
    {
        if (existing != null)
        {
            return existing with { IsVisible = isVisible };
        }

        return new WidgetLayoutConfig(
            WidgetId: widgetId,
            LeftDip: fallbackLeft,
            TopDip: fallbackTop,
            WidthDip: fallbackWidth,
            HeightDip: fallbackHeight,
            MonitorDeviceName: fallbackMonitor,
            IsGhostMode: fallbackGhost,
            IsVisible: isVisible
        );
    }

    /// <summary>
    /// Creates a configuration with IsVisible = false, preserving existing position, size, monitor, and ghost mode.
    /// </summary>
    public static WidgetLayoutConfig CreateHiddenConfig(
        WidgetLayoutConfig? existing,
        string widgetId,
        double fallbackLeft = 60,
        double fallbackTop = 60,
        double fallbackWidth = 172,
        double fallbackHeight = 80,
        string fallbackMonitor = @"\\.\DISPLAY1",
        bool fallbackGhost = false)
    {
        return SetVisibility(existing, widgetId, isVisible: false, fallbackLeft, fallbackTop, fallbackWidth, fallbackHeight, fallbackMonitor, fallbackGhost);
    }

    /// <summary>
    /// Captured geometric and monitor snapshot of a widget window before closure.
    /// Can be recorded while a window is still live and applied safely after close.
    /// </summary>
    public record WidgetStateSnapshot(
        double LeftDip,
        double TopDip,
        double WidthDip,
        double HeightDip,
        string MonitorDeviceName,
        bool IsGhostMode);

    /// <summary>
    /// Creates a hidden layout configuration (IsVisible = false) applying a pre-close captured snapshot,
    /// or falling back to existing/default layout attributes.
    /// </summary>
    public static WidgetLayoutConfig CreateHiddenConfigFromSnapshot(
        WidgetLayoutConfig? existing,
        string widgetId,
        WidgetStateSnapshot? snapshot)
    {
        double left = snapshot?.LeftDip ?? existing?.LeftDip ?? 60;
        double top = snapshot?.TopDip ?? existing?.TopDip ?? 60;
        double width = snapshot?.WidthDip ?? existing?.WidthDip ?? 172;
        double height = snapshot?.HeightDip ?? existing?.HeightDip ?? 80;
        string monitor = snapshot?.MonitorDeviceName ?? existing?.MonitorDeviceName ?? @"\\.\DISPLAY1";
        bool isGhost = snapshot?.IsGhostMode ?? existing?.IsGhostMode ?? false;

        return new WidgetLayoutConfig(
            WidgetId: widgetId,
            LeftDip: left,
            TopDip: top,
            WidthDip: width,
            HeightDip: height,
            MonitorDeviceName: monitor,
            IsGhostMode: isGhost,
            IsVisible: false
        );
    }

    /// <summary>
    /// Creates a configuration with IsVisible = true, preserving or updating DIPs and saved settings.
    /// </summary>
    public static WidgetLayoutConfig CreateVisibleConfig(
        WidgetLayoutConfig? existing,
        string widgetId,
        double actualLeft,
        double actualTop,
        double actualWidth,
        double actualHeight,
        string? monitorDevice = null,
        bool? isGhostMode = null)
    {
        return new WidgetLayoutConfig(
            WidgetId: widgetId,
            LeftDip: actualLeft,
            TopDip: actualTop,
            WidthDip: actualWidth > 0 ? actualWidth : (existing?.WidthDip ?? 172),
            HeightDip: actualHeight > 0 ? actualHeight : (existing?.HeightDip ?? 80),
            MonitorDeviceName: monitorDevice ?? existing?.MonitorDeviceName ?? @"\\.\DISPLAY1",
            IsGhostMode: isGhostMode ?? existing?.IsGhostMode ?? false,
            IsVisible: true
        );
    }
}
