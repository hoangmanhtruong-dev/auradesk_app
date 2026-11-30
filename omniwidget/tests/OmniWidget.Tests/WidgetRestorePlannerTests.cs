using System;
using System.Collections.Generic;
using OmniWidget.App.Services;
using OmniWidget.Core.Storage;
using Xunit;

namespace OmniWidget.Tests;

public class WidgetRestorePlannerTests
{
    [Fact]
    public void PlanRestore_NullOrEmptyLayouts_ReturnsEmpty()
    {
        // Act & Assert
        Assert.Empty(WidgetRestorePlanner.PlanRestore(null));
        Assert.Empty(WidgetRestorePlanner.PlanRestore(new Dictionary<string, WidgetLayoutConfig>()));
    }

    [Fact]
    public void PlanRestore_UnsupportedIdsAndInvisibleWidgets_AreIgnored()
    {
        // Arrange
        var layouts = new Dictionary<string, WidgetLayoutConfig>
        {
            // Unsupported widget IDs
            ["omniwidget.finance.stock"] = new("omniwidget.finance.stock", 10, 10, 172, 80, "DISPLAY1", false, true),
            ["unknown.custom.widget"] = new("unknown.custom.widget", 20, 20, 172, 80, "DISPLAY1", false, true),

            // Supported widget IDs, but IsVisible is false
            ["omniwidget.base.clock"] = new("omniwidget.base.clock", 60, 60, 172, 80, "DISPLAY1", false, false),
            ["omniwidget.studylocal.lunarcalendar"] = new("omniwidget.studylocal.lunarcalendar", 60, 160, 172, 172, "DISPLAY1", false, false)
        };

        // Act
        var result = WidgetRestorePlanner.PlanRestore(layouts);

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public void PlanRestore_ReturnsVisibleSupportedWidgets_InFixedOrderRegardlessOfDictionaryOrder()
    {
        // Arrange: Populate dictionary in reverse / random order
        var layouts = new Dictionary<string, WidgetLayoutConfig>
        {
            ["omniwidget.studylocal.schedule"] = new("omniwidget.studylocal.schedule", 250, 160, 356, 172, "DISPLAY1", false, true),
            ["omniwidget.studylocal.deadline"] = new("omniwidget.studylocal.deadline", 250, 60, 172, 80, "DISPLAY1", false, true),
            ["omniwidget.studylocal.lunarcalendar"] = new("omniwidget.studylocal.lunarcalendar", 60, 160, 172, 172, "DISPLAY1", false, true),
            ["omniwidget.base.clock"] = new("omniwidget.base.clock", 60, 60, 172, 80, "DISPLAY1", false, true)
        };

        // Act
        var result = WidgetRestorePlanner.PlanRestore(layouts);

        // Assert: Fixed order must be Clock -> LunarCalendar -> Deadline -> Schedule
        Assert.Equal(4, result.Count);
        Assert.Equal("omniwidget.base.clock", result[0]);
        Assert.Equal("omniwidget.studylocal.lunarcalendar", result[1]);
        Assert.Equal("omniwidget.studylocal.deadline", result[2]);
        Assert.Equal("omniwidget.studylocal.schedule", result[3]);
    }

    [Fact]
    public void PlanRestore_DuplicatesCannotOccur()
    {
        // Arrange: All supported widgets visible
        var layouts = new Dictionary<string, WidgetLayoutConfig>(StringComparer.OrdinalIgnoreCase)
        {
            ["omniwidget.base.clock"] = new("omniwidget.base.clock", 60, 60, 172, 80, "DISPLAY1", false, true),
            ["omniwidget.studylocal.lunarcalendar"] = new("omniwidget.studylocal.lunarcalendar", 60, 160, 172, 172, "DISPLAY1", false, true),
            ["omniwidget.studylocal.deadline"] = new("omniwidget.studylocal.deadline", 250, 60, 172, 80, "DISPLAY1", false, true),
            ["omniwidget.studylocal.schedule"] = new("omniwidget.studylocal.schedule", 250, 160, 356, 172, "DISPLAY1", false, true)
        };

        // Act
        var result = WidgetRestorePlanner.PlanRestore(layouts);

        // Assert
        Assert.Equal(result.Distinct().Count(), result.Count);
        var seen = new HashSet<string>();
        foreach (var id in result)
        {
            Assert.True(seen.Add(id), $"Duplicate widget ID detected in restore plan: {id}");
        }
    }

    [Fact]
    public void SetVisibility_PreservesPositionSizeMonitorGhost_AndOnlyChangesIsVisible()
    {
        // Arrange
        var existing = new WidgetLayoutConfig(
            WidgetId: "omniwidget.studylocal.lunarcalendar",
            LeftDip: 123.5,
            TopDip: 456.75,
            WidthDip: 172.0,
            HeightDip: 172.0,
            MonitorDeviceName: @"\\.\DISPLAY2",
            IsGhostMode: true,
            IsVisible: true
        );

        // Act: Change to hidden
        var hidden = WidgetRestorePlanner.SetVisibility(existing, existing.WidgetId, isVisible: false);

        // Assert: All coordinates and flags preserved, only IsVisible flipped
        Assert.Equal(existing.WidgetId, hidden.WidgetId);
        Assert.Equal(existing.LeftDip, hidden.LeftDip);
        Assert.Equal(existing.TopDip, hidden.TopDip);
        Assert.Equal(existing.WidthDip, hidden.WidthDip);
        Assert.Equal(existing.HeightDip, hidden.HeightDip);
        Assert.Equal(existing.MonitorDeviceName, hidden.MonitorDeviceName);
        Assert.Equal(existing.IsGhostMode, hidden.IsGhostMode);
        Assert.False(hidden.IsVisible);

        // Act: Change to visible
        var visibleAgain = WidgetRestorePlanner.SetVisibility(hidden, hidden.WidgetId, isVisible: true);

        // Assert
        Assert.Equal(existing.WidgetId, visibleAgain.WidgetId);
        Assert.Equal(existing.LeftDip, visibleAgain.LeftDip);
        Assert.Equal(existing.TopDip, visibleAgain.TopDip);
        Assert.Equal(existing.WidthDip, visibleAgain.WidthDip);
        Assert.Equal(existing.HeightDip, visibleAgain.HeightDip);
        Assert.Equal(existing.MonitorDeviceName, visibleAgain.MonitorDeviceName);
        Assert.Equal(existing.IsGhostMode, visibleAgain.IsGhostMode);
        Assert.True(visibleAgain.IsVisible);
    }

    [Fact]
    public void SetVisibility_NullExisting_UsesFallbacksAndAppliesVisibility()
    {
        // Act
        var config = WidgetRestorePlanner.SetVisibility(
            existing: null,
            widgetId: "omniwidget.base.clock",
            isVisible: true,
            fallbackLeft: 80,
            fallbackTop: 90,
            fallbackWidth: 172,
            fallbackHeight: 80,
            fallbackMonitor: @"\\.\DISPLAY1",
            fallbackGhost: false
        );

        // Assert
        Assert.Equal("omniwidget.base.clock", config.WidgetId);
        Assert.Equal(80, config.LeftDip);
        Assert.Equal(90, config.TopDip);
        Assert.Equal(172, config.WidthDip);
        Assert.Equal(80, config.HeightDip);
        Assert.Equal(@"\\.\DISPLAY1", config.MonitorDeviceName);
        Assert.False(config.IsGhostMode);
        Assert.True(config.IsVisible);
    }

    [Fact]
    public void CreateHiddenConfigFromSnapshot_PreservesSnapshotCoordinatesAndSetsInvisible()
    {
        // Arrange
        var existing = new WidgetLayoutConfig(
            WidgetId: "omniwidget.base.clock",
            LeftDip: 60,
            TopDip: 60,
            WidthDip: 172,
            HeightDip: 80,
            MonitorDeviceName: @"\\.\DISPLAY1",
            IsGhostMode: false,
            IsVisible: true
        );

        var snapshot = new WidgetRestorePlanner.WidgetStateSnapshot(
            LeftDip: 320,
            TopDip: 450,
            WidthDip: 172,
            HeightDip: 80,
            MonitorDeviceName: @"\\.\DISPLAY2",
            IsGhostMode: true
        );

        // Act
        var hidden = WidgetRestorePlanner.CreateHiddenConfigFromSnapshot(existing, "omniwidget.base.clock", snapshot);

        // Assert
        Assert.Equal("omniwidget.base.clock", hidden.WidgetId);
        Assert.Equal(320, hidden.LeftDip);
        Assert.Equal(450, hidden.TopDip);
        Assert.Equal(172, hidden.WidthDip);
        Assert.Equal(80, hidden.HeightDip);
        Assert.Equal(@"\\.\DISPLAY2", hidden.MonitorDeviceName);
        Assert.True(hidden.IsGhostMode);
        Assert.False(hidden.IsVisible);
    }

    [Fact]
    public void HideWidgetSequencing_EnsuresFinalPersistedStateIsInvisible()
    {
        // Simulates the exact HideWidget lifecycle without launching WPF Window:
        // 1. Initial state in storage: widget is visible
        var storage = new Dictionary<string, WidgetLayoutConfig>
        {
            ["omniwidget.base.clock"] = new("omniwidget.base.clock", 100, 200, 172, 80, @"\\.\DISPLAY1", false, true)
        };

        // 2. Pre-close snapshot captured while widget was at new position
        var snapshot = new WidgetRestorePlanner.WidgetStateSnapshot(150, 250, 172, 80, @"\\.\DISPLAY1", false);

        // 3. Post-close persist: BaseWidgetWindow no longer calls SaveCurrentLayout on OnClosed
        // Manager writes CreateHiddenConfigFromSnapshot AFTER close
        var finalConfig = WidgetRestorePlanner.CreateHiddenConfigFromSnapshot(
            storage["omniwidget.base.clock"],
            "omniwidget.base.clock",
            snapshot);
        storage["omniwidget.base.clock"] = finalConfig;

        // Assert
        Assert.False(storage["omniwidget.base.clock"].IsVisible);
        Assert.Equal(150, storage["omniwidget.base.clock"].LeftDip);
        Assert.Equal(250, storage["omniwidget.base.clock"].TopDip);
    }
}
