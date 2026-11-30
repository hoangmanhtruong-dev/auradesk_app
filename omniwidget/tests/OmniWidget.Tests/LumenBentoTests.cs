using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using OmniWidget.Core.Models;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.Core.Snapping;
using OmniWidget.Packs.Base.ViewModels;
using OmniWidget.Packs.Base.Views;
using OmniWidget.Packs.PCMaster.ViewModels;
using OmniWidget.Packs.PCMaster.Views;
using OmniWidget.Packs.Productivity.ViewModels;
using OmniWidget.Packs.Productivity.Views;
using OmniWidget.UI.Controls;
using Xunit;

namespace OmniWidget.Tests;

public class LumenBentoTests
{
    private class FakeGamingModeService : IGamingModeService
    {
        public bool IsFullscreenAppActive { get; set; }
        public event EventHandler<GamingModeEventArgs>? StateChanged;

        public void StartMonitoring() { }
        public void StopMonitoring() { }
        public void Dispose() { }

        public void SetFullscreen(bool active)
        {
            IsFullscreenAppActive = active;
            StateChanged?.Invoke(this, new GamingModeEventArgs(active, active ? "game.exe" : ""));
        }
    }

    private static void RunOnSta(Action action)
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                exception = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (exception != null)
        {
            throw new TargetInvocationException(exception);
        }
    }

    // ========================================================
    // 1. LumenGlassPanel Tests
    // ========================================================
    [Fact]
    public void LumenGlassPanel_DefaultProperties_InitializedCorrectly()
    {
        RunOnSta(() =>
        {
            var panel = new LumenGlassPanel();

            Assert.Equal(new CornerRadius(20), panel.CornerRadius);
            Assert.False(panel.IsGamingFrozen);
            Assert.True(panel.ShowSpecularBorder);
            Assert.Null(panel.GlassBackground);
            Assert.Null(panel.ChameleonTint);
            Assert.Null(panel.SpecularBorderBrush);
        });
    }

    [Fact]
    public void LumenGlassPanel_PropertyChanges_ReflectValues()
    {
        RunOnSta(() =>
        {
            var panel = new LumenGlassPanel();
            panel.IsGamingFrozen = true;
            Assert.True(panel.IsGamingFrozen);

            panel.CornerRadius = new CornerRadius(24);
            Assert.Equal(new CornerRadius(24), panel.CornerRadius);

            var testBrush = new SolidColorBrush(Colors.SkyBlue);
            panel.ChameleonTint = testBrush;
            Assert.Equal(testBrush, panel.ChameleonTint);

            panel.ShowSpecularBorder = false;
            Assert.False(panel.ShowSpecularBorder);
        });
    }

    // ========================================================
    // 2. Bento Snapping & Magnetic Fusion Tests
    // ========================================================
    [Fact]
    public void SnappingEngine_BentoSnappedPosition_SnapsNearAdjacentEdge()
    {
        var engine = new SnappingEngine();
        var others = new List<(string Id, WidgetPosition Position)>
        {
            ("w1", new WidgetPosition(100, 100, 172, 80))
        };

        // Kéo widget đến gần cạnh phải của w1 (100 + 172 + 12 = 284)
        // Thử vị trí 280 (cách 4 DIPs) và 102 (cách 2 DIPs)
        var result = engine.CalculateBentoSnappedPosition(
            widgetId: "w2",
            currentXDip: 280,
            currentYDip: 102,
            widthDip: 172,
            heightDip: 80,
            otherWidgets: others,
            screenWidthDip: 1920,
            screenHeightDip: 1080,
            snapThresholdDip: 12.0
        );

        Assert.NotNull(result);
        Assert.True(result.IsSnappedToWidget);
        Assert.Equal("w1", result.SnappedWidgetId);
        Assert.True(result.CanFuse);
        // Tọa độ X sau khi snap phải là 284 (khoảng cách 12 DIPs theo chuẩn Bento)
        Assert.Equal(284, result.Position.XDip);
        Assert.Equal(100, result.Position.YDip); // Snap vào mép trên cùng hàng
    }

    [Fact]
    public void SnappingEngine_BentoFusionGroup_AttachesAndCalculatesPositions()
    {
        var group = new BentoFusionGroup { AnchorWidgetId = "w1" };
        Assert.False(group.IsFused);

        group.FuseWidget("w2", offsetX: 184, offsetY: 0); // 172 + 12 gap = 184
        Assert.True(group.IsFused);
        Assert.Contains("w2", group.FusedWidgetIds);

        var positions = group.CalculateFusedPositions(anchorX: 100, anchorY: 100);
        Assert.True(positions.ContainsKey("w2"));
        Assert.Equal(284, positions["w2"].TargetX);
        Assert.Equal(100, positions["w2"].TargetY);

        bool removed = group.DetachWidget("w2");
        Assert.True(removed);
        Assert.False(group.IsFused);
    }

    [Fact]
    public void SnappingEngine_ShouldDetachFusion_CorrectThresholdBehavior()
    {
        var engine = new SnappingEngine();

        // Di chuyển nhỏ (delta distance <= 40 DIPs) không gỡ liên kết
        Assert.False(engine.ShouldDetachFusion(100, 100, 110, 105, 40));
        Assert.False(engine.ShouldDetachFusion(100, 100, 140, 100, 40));

        // Di chuyển mạnh (> 40 DIPs) gỡ liên kết Bento
        Assert.True(engine.ShouldDetachFusion(100, 100, 145, 100, 40));
        Assert.True(engine.ShouldDetachFusion(100, 100, 100, 150, 40));
    }

    // ========================================================
    // 3. App Dock Widget ViewModel Tests
    // ========================================================
    [Fact]
    public void AppDockWidgetViewModel_InitializesWithDefaultApps()
    {
        var gaming = new FakeGamingModeService();
        var vm = new AppDockWidgetViewModel(gaming);

        Assert.NotEmpty(vm.AllApps);
        Assert.Equal("All", vm.SelectedCategory);
        Assert.Equal(vm.AllApps.Count, vm.FilteredApps.Count);
    }

    [Fact]
    public void AppDockWidgetViewModel_FiltersByCategory()
    {
        var gaming = new FakeGamingModeService();
        var vm = new AppDockWidgetViewModel(gaming);

        vm.SelectCategory("Work");
        Assert.Equal("Work", vm.SelectedCategory);
        Assert.All(vm.FilteredApps, app => Assert.Equal("Work", app.Category));

        vm.SelectCategory("Media");
        Assert.Equal("Media", vm.SelectedCategory);
        Assert.All(vm.FilteredApps, app => Assert.Equal("Media", app.Category));

        vm.SelectCategory("All");
        Assert.Equal(vm.AllApps.Count, vm.FilteredApps.Count);
    }

    [Fact]
    public void AppDockWidgetViewModel_FiltersBySearchText()
    {
        var gaming = new FakeGamingModeService();
        var vm = new AppDockWidgetViewModel(gaming);

        vm.SearchText = "Terminal";
        Assert.Single(vm.FilteredApps);
        Assert.Equal("Terminal", vm.FilteredApps[0].Name);

        vm.SearchText = "";
        Assert.Equal(vm.AllApps.Count, vm.FilteredApps.Count);
    }

    [Fact]
    public void AppDockWidgetViewModel_FreezesOnGamingMode()
    {
        var gaming = new FakeGamingModeService();
        var vm = new AppDockWidgetViewModel(gaming);

        Assert.False(vm.IsFrozen);

        gaming.SetFullscreen(true);
        Assert.True(vm.IsFrozen);

        gaming.SetFullscreen(false);
        Assert.False(vm.IsFrozen);
    }

    // ========================================================
    // 4. Control Center Widget ViewModel Tests
    // ========================================================
    [Fact]
    public void ControlCenterWidgetViewModel_DeviceSelectionWorks()
    {
        var gaming = new FakeGamingModeService();
        var vm = new ControlCenterWidgetViewModel(gaming);

        Assert.NotEmpty(vm.Devices);
        var initialSelected = vm.SelectedDevice;
        Assert.NotNull(initialSelected);

        var secondDevice = vm.Devices.First(d => d != initialSelected);
        vm.SelectDevice(secondDevice);

        Assert.Equal(secondDevice, vm.SelectedDevice);
        Assert.True(secondDevice.IsActive);
        Assert.False(initialSelected.IsActive);
    }

    [Fact]
    public void ControlCenterWidgetViewModel_VolumeAndToggles()
    {
        var gaming = new FakeGamingModeService();
        var vm = new ControlCenterWidgetViewModel(gaming);

        vm.Volume = 75;
        Assert.Equal(75, vm.Volume);
        Assert.Equal("75%", vm.VolumeText);

        bool initialMute = vm.IsMuted;
        vm.ToggleMute();
        Assert.Equal(!initialMute, vm.IsMuted);

        bool initialHdr = vm.IsHdrEnabled;
        vm.ToggleHdr();
        Assert.Equal(!initialHdr, vm.IsHdrEnabled);
    }

    [Fact]
    public void ControlCenterWidgetViewModel_FreezesOnGamingMode()
    {
        var gaming = new FakeGamingModeService();
        var vm = new ControlCenterWidgetViewModel(gaming);

        gaming.SetFullscreen(true);
        Assert.True(vm.IsFrozen);

        gaming.SetFullscreen(false);
        Assert.False(vm.IsFrozen);
    }

    // ========================================================
    // 5. Music Coverflow Widget ViewModel Tests
    // ========================================================
    [Fact]
    public void MusicCoverflowWidgetViewModel_InitializesAndNavigatesPlaylist()
    {
        var gaming = new FakeGamingModeService();
        var vm = new MusicCoverflowWidgetViewModel(gaming);

        Assert.NotEmpty(vm.Tracks);
        Assert.NotNull(vm.CurrentTrack);

        var firstTrack = vm.CurrentTrack;
        vm.SkipNext();

        Assert.NotEqual(firstTrack.Title, vm.CurrentTrack.Title);

        vm.SkipPrevious();
        Assert.Equal(firstTrack.Title, vm.CurrentTrack.Title);
    }

    [Fact]
    public void MusicCoverflowWidgetViewModel_PlayPauseAndFreeze()
    {
        var gaming = new FakeGamingModeService();
        var vm = new MusicCoverflowWidgetViewModel(gaming);

        Assert.True(vm.IsPlaying);

        vm.TogglePlayPause();
        Assert.False(vm.IsPlaying);

        gaming.SetFullscreen(true);
        Assert.True(vm.IsFrozen);

        gaming.SetFullscreen(false);
        Assert.False(vm.IsFrozen);
    }

    // ========================================================
    // 6. Sticky Notes Widget ViewModel Tests
    // ========================================================
    [Fact]
    public void StickyNotesWidgetViewModel_AddsDeletesAndFiltersNotes()
    {
        var gaming = new FakeGamingModeService();
        var vm = new StickyNotesWidgetViewModel(gaming);

        int initialCount = vm.AllNotes.Count;

        vm.AddNote();
        Assert.Equal(initialCount + 1, vm.AllNotes.Count);

        var added = vm.AllNotes[0];
        added.Title = "UniqueSticky123";
        added.Content = "Testing filtering and deletion";

        // Filter
        vm.SearchQuery = "UniqueSticky123";
        Assert.Single(vm.FilteredNotes);

        vm.SearchQuery = "";
        Assert.Equal(initialCount + 1, vm.FilteredNotes.Count);

        // Delete note
        vm.DeleteNote(added);
        Assert.Equal(initialCount, vm.AllNotes.Count);
    }

    [Fact]
    public void StickyNotesWidgetViewModel_FreezesOnGamingMode()
    {
        var gaming = new FakeGamingModeService();
        var vm = new StickyNotesWidgetViewModel(gaming);

        gaming.SetFullscreen(true);
        Assert.True(vm.IsFrozen);

        gaming.SetFullscreen(false);
        Assert.False(vm.IsFrozen);
    }

    // ========================================================
    // 7. Reactive Visuals, View Instantiation & Snapping Re-Verification
    // ========================================================
    [Fact]
    public void LumenGlassPanel_ReactivePropertyBinding_UpdatesChassisVisuals()
    {
        RunOnSta(() =>
        {
            var panel = new LumenGlassPanel();
            panel.ApplyTemplate();

            var shell = panel.Template.FindName("PART_ShellBorder", panel) as Border;
            Assert.NotNull(shell);

            // Initially default glass background and default specular border
            Assert.Equal(panel.EffectiveGlassBackground, shell.Background);
            Assert.Equal(panel.EffectiveSpecularBorder, shell.BorderBrush);

            // Dynamically change GlassBackground
            var customBg = new SolidColorBrush(System.Windows.Media.Color.FromArgb(100, 30, 40, 50));
            panel.GlassBackground = customBg;
            Assert.Equal(customBg, panel.EffectiveGlassBackground);
            Assert.Equal(customBg, shell.Background);

            // Dynamically hide specular border
            panel.ShowSpecularBorder = false;
            Assert.Equal(System.Windows.Media.Brushes.Transparent, panel.EffectiveSpecularBorder);
            Assert.Equal(System.Windows.Media.Brushes.Transparent, shell.BorderBrush);

            // Dynamically re-enable specular border with custom brush
            panel.ShowSpecularBorder = true;
            var customBorder = new SolidColorBrush(System.Windows.Media.Colors.LightGoldenrodYellow);
            panel.SpecularBorderBrush = customBorder;
            Assert.Equal(customBorder, panel.EffectiveSpecularBorder);
            Assert.Equal(customBorder, shell.BorderBrush);
        });
    }

    [Fact]
    public void LumenViews_InstantiationOnSta_SucceedsWithoutExceptions()
    {
        RunOnSta(() =>
        {
            var gaming = new FakeGamingModeService();

            var dockVm = new AppDockWidgetViewModel(gaming);
            var dockView = new AppDockWidgetView { DataContext = dockVm };
            Assert.NotNull(dockView);
            Assert.Equal(356, dockView.Width);
            Assert.Equal(172, dockView.Height);

            var notesVm = new StickyNotesWidgetViewModel(gaming);
            var notesView = new StickyNotesWidgetView { DataContext = notesVm };
            Assert.NotNull(notesView);
            Assert.Equal(172, notesView.Width);
            Assert.Equal(172, notesView.Height);

            var ccVm = new ControlCenterWidgetViewModel(gaming);
            var ccView = new ControlCenterWidgetView { DataContext = ccVm };
            Assert.NotNull(ccView);
            Assert.Equal(356, ccView.Width);
            Assert.Equal(172, ccView.Height);

            var musicVm = new MusicCoverflowWidgetViewModel(gaming);
            var musicView = new MusicCoverflowWidgetView { DataContext = musicVm };
            Assert.NotNull(musicView);
            Assert.Equal(356, musicView.Width);
            Assert.Equal(172, musicView.Height);

            var sysmonVm = new SystemMonitorStandByWidgetViewModel(gaming);
            var sysmonView = new SystemMonitorStandByWidgetView { DataContext = sysmonVm };
            Assert.NotNull(sysmonView);
            Assert.Equal(356, sysmonView.Width);
            Assert.Equal(172, sysmonView.Height);
        });
    }

    [Fact]
    public void SnappingEngine_BentoFusion_RejectsOverlappingWidgets()
    {
        var engine = new SnappingEngine();
        var others = new List<(string Id, WidgetPosition Position)>
        {
            ("w1", new WidgetPosition(100, 100, 172, 80))
        };

        // Widget placed coincident/overlapping exactly at (100, 100)
        var result = engine.CalculateBentoSnappedPosition(
            widgetId: "w2",
            currentXDip: 100,
            currentYDip: 100,
            widthDip: 172,
            heightDip: 80,
            otherWidgets: others,
            screenWidthDip: 1920,
            screenHeightDip: 1080
        );

        Assert.NotNull(result);
        // Coincident overlap must NOT be reported as fusion-eligible
        Assert.False(result.CanFuse);
        Assert.False(result.IsSnappedToWidget);
    }

    [Fact]
    public void DigitalClockWidgetViewModel_SunArcCoordinates_CalculatedDynamically()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new DigitalClockWidgetViewModel(gaming);

        // Morning (6 AM, sunrise)
        vm.UpdateTime(new DateTime(2026, 11, 14, 6, 0, 0));
        Assert.True(vm.IsSunVisible);
        Assert.Equal(0.0, vm.SunProgressPercentage, 2);
        Assert.True(vm.SunXOffsetDip < 5.0, $"Sunrise X should be near left horizon but was {vm.SunXOffsetDip}");
        Assert.True(vm.SunYOffsetDip > 10.0, $"Sunrise Y should be near horizon base but was {vm.SunYOffsetDip}");

        // Noon (12 PM, zenith)
        vm.UpdateTime(new DateTime(2026, 11, 14, 12, 0, 0));
        Assert.True(vm.IsSunVisible);
        Assert.Equal(0.5, vm.SunProgressPercentage, 2);
        Assert.True(Math.Abs(vm.SunXOffsetDip - 15.5) < 1.0, $"Noon X should be centered ~15.5 but was {vm.SunXOffsetDip}");
        Assert.True(vm.SunYOffsetDip < 2.0, $"Noon Y should be at apex near top but was {vm.SunYOffsetDip}");

        // Sunset (6 PM)
        vm.UpdateTime(new DateTime(2026, 11, 14, 18, 0, 0));
        Assert.Equal(1.0, vm.SunProgressPercentage, 2);
        Assert.True(vm.SunXOffsetDip > 28.0, $"Sunset X should be near right horizon but was {vm.SunXOffsetDip}");
        Assert.True(vm.SunYOffsetDip > 10.0, $"Sunset Y should be near horizon base but was {vm.SunYOffsetDip}");
    }
}
