using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OmniWidget.App.Services;
using OmniWidget.App.ViewModels;
using OmniWidget.Core.Models;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.Core.Storage;
using OmniWidget.Packs.Base;
using OmniWidget.Packs.Base.ViewModels;
using OmniWidget.Packs.Base.Views;
using OmniWidget.Packs.StudyAndLocal.Services;
using OmniWidget.Store.Catalog;
using OmniWidget.Store.Licensing;
using OmniWidget.Store.Trial;
using OmniWidget.UI.Themes;
using Xunit;

namespace OmniWidget.Tests;

public class StandByWidgetsPhase2Tests
{
    private class FakeGamingModeService : IGamingModeService
    {
        public bool IsFullscreenAppActive { get; set; }
        public event EventHandler<GamingModeEventArgs>? StateChanged;

        public void StartMonitoring() { }
        public void StopMonitoring() { }
        public void Dispose() { }

        public void TriggerStateChange(bool active)
        {
            IsFullscreenAppActive = active;
            StateChanged?.Invoke(this, new GamingModeEventArgs(active, "game.exe"));
        }
    }

    private class TestWindowManager : IWidgetWindowManager
    {
        public HashSet<string> OpenWidgets { get; } = new();
        public event EventHandler? StateChanged;

        public void RaiseStateChanged() => StateChanged?.Invoke(this, EventArgs.Empty);
        public bool IsWidgetOpen(string widgetId) => OpenWidgets.Contains(widgetId);
        public void ToggleWidget(string widgetId)
        {
            if (OpenWidgets.Contains(widgetId)) OpenWidgets.Remove(widgetId);
            else OpenWidgets.Add(widgetId);
            RaiseStateChanged();
        }
        public void ShowWidget(string widgetId)
        {
            OpenWidgets.Add(widgetId);
            RaiseStateChanged();
        }
        public void HideWidget(string widgetId)
        {
            OpenWidgets.Remove(widgetId);
            RaiseStateChanged();
        }
        public void ToggleGhostMode(string widgetId) { }
        public void ToggleAllGhostMode() { }
        public bool IsGhostMode(string widgetId) => false;
        public void SetWidgetPosition(string widgetId, double left, double top) { }
        public void HideAllWidgets() => OpenWidgets.Clear();
        public void ShowAllWidgets()
        {
            OpenWidgets.Add("omniwidget.base.clock");
            OpenWidgets.Add("omniwidget.studylocal.lunarcalendar");
            OpenWidgets.Add("omniwidget.studylocal.deadline");
            OpenWidgets.Add("omniwidget.studylocal.schedule");
            RaiseStateChanged();
        }
        public void ToggleAllWidgets() { }
        public bool AreAnyWidgetsOpen() => OpenWidgets.Count > 0;
        public IReadOnlyCollection<string> GetOpenWidgetIds() => OpenWidgets.ToList();
        public IEnumerable<WidgetPosition> GetOtherWidgetPositions(string currentWidgetId) => Enumerable.Empty<WidgetPosition>();
        public void RestoreVisibleWidgetsOnStartup() { }
    }

    // =========================================================================
    // 1. METADATA & DEFINITIONS TESTS
    // =========================================================================
    [Fact]
    public void WorldClockTrioDefinition_HasExactSpecificationMetadata()
    {
        var def = new WorldClockTrioDefinition();

        Assert.Equal("omniwidget.base.worldclocktrio", def.Id);
        Assert.Equal(StoreAddOnIds.BasePack, def.PackId);
        Assert.Equal("Đồng Hồ Thế Giới Trio", def.DisplayName);
        Assert.False(string.IsNullOrWhiteSpace(def.Description));
        Assert.Equal(WidgetSize.Large, def.DefaultSize);
        Assert.Equal(WidgetSize.Large, def.SupportedSizes);
        Assert.Equal(typeof(WorldClockTrioWidgetView), def.ViewType);
        Assert.Equal(typeof(WorldClockTrioWidgetViewModel), def.ViewModelType);
        Assert.False(def.RequiresNetwork);
    }

    [Fact]
    public void SystemMonitorStandByDefinition_HasExactSpecificationMetadata()
    {
        var def = new SystemMonitorStandByDefinition();

        Assert.Equal("omniwidget.base.systemmonitor", def.Id);
        Assert.Equal(StoreAddOnIds.BasePack, def.PackId);
        Assert.Equal("System Monitor StandBy", def.DisplayName);
        Assert.False(string.IsNullOrWhiteSpace(def.Description));
        Assert.Equal(WidgetSize.Large, def.DefaultSize);
        Assert.Equal(WidgetSize.Large, def.SupportedSizes);
        Assert.Equal(typeof(SystemMonitorStandByWidgetView), def.ViewType);
        Assert.Equal(typeof(SystemMonitorStandByWidgetViewModel), def.ViewModelType);
        Assert.False(def.RequiresNetwork);
    }

    [Fact]
    public void BasePackModule_ContainsBothPhase2StandByDefinitions()
    {
        var module = new BasePackModule();

        Assert.Contains(module.Widgets, w => w.Id == "omniwidget.base.worldclocktrio");
        Assert.Contains(module.Widgets, w => w.Id == "omniwidget.base.systemmonitor");
    }

    // =========================================================================
    // 2. WIDGET 3: WORLD CLOCK TRIO VIEWMODEL TESTS
    // =========================================================================
    [Fact]
    public void WorldClockTrio_InitializesThreeCitiesWithHanoiLocal()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new WorldClockTrioWidgetViewModel(gaming);

        Assert.Equal(3, vm.Cities.Count);
        Assert.Equal("HÀ NỘI", vm.Hanoi.CityName);
        Assert.True(vm.Hanoi.IsLocal);

        Assert.Equal("TOKYO", vm.Tokyo.CityName);
        Assert.False(vm.Tokyo.IsLocal);

        Assert.Equal("NEW YORK", vm.NewYork.CityName);
        Assert.False(vm.NewYork.IsLocal);

        Assert.NotNull(vm.HanoiTimeFormatted);
        Assert.NotNull(vm.TokyoTimeFormatted);
        Assert.NotNull(vm.NewYorkTimeFormatted);
    }

    [Fact]
    public void WorldClockTrio_CalculatesAccurateAnglesAndTimesForFixedUtc()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new WorldClockTrioWidgetViewModel(gaming);

        // Nov 15, 2026, 14:30:00 UTC
        // Hà Nội (UTC+7): 21:30
        // Tokyo (UTC+9): 23:30
        // New York (UTC-5 standard): 09:30
        var utcDate = new DateTime(2026, 11, 15, 14, 30, 0, DateTimeKind.Utc);
        vm.UpdateTime(utcDate);

        // Hà Nội: 21:30 -> Hour 9.5 -> 9.5 * 30 = 285 deg; Minute 30 -> 180 deg
        Assert.Equal("21:30", vm.HanoiTimeFormatted);
        Assert.Equal(285.0, vm.HanoiHourAngle, 1);
        Assert.Equal(180.0, vm.HanoiMinuteAngle, 1);
        Assert.Equal("Hôm nay", vm.HanoiDayDelta);

        // Tokyo: 23:30 -> Hour 11.5 -> 11.5 * 30 = 345 deg; Minute 30 -> 180 deg
        Assert.Equal("23:30", vm.TokyoTimeFormatted);
        Assert.Equal(345.0, vm.TokyoHourAngle, 1);
        Assert.Equal(180.0, vm.TokyoMinuteAngle, 1);
        Assert.Equal("Hôm nay", vm.TokyoDayDelta);

        // New York: 09:30 -> Hour 9.5 -> 9.5 * 30 = 285 deg; Minute 30 -> 180 deg
        Assert.Equal("09:30", vm.NewYorkTimeFormatted);
        Assert.Equal(285.0, vm.NewYorkHourAngle, 1);
        Assert.Equal(180.0, vm.NewYorkMinuteAngle, 1);
        Assert.Equal("Hôm nay", vm.NewYorkDayDelta);
    }

    [Fact]
    public void WorldClockTrio_CalculatesDayDeltaLabels_HomQuaAndNgayMai()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new WorldClockTrioWidgetViewModel(gaming);

        // Case 1: Early morning Hà Nội (Nov 15, 02:00 -> UTC Nov 14, 19:00)
        // New York is Nov 14, 14:00 (Previous Day -> "Hôm qua")
        var earlyHanoiUtc = new DateTime(2026, 11, 14, 19, 0, 0, DateTimeKind.Utc);
        vm.UpdateTime(earlyHanoiUtc);

        Assert.Equal("02:00", vm.HanoiTimeFormatted);
        Assert.Equal("Hôm nay", vm.HanoiDayDelta);
        Assert.Equal("Hôm qua", vm.NewYorkDayDelta);

        // Case 2: Late night Hà Nội (Nov 15, 23:30 -> UTC Nov 15, 16:30)
        // Tokyo is Nov 16, 01:30 (Next Day -> "Ngày mai")
        var lateHanoiUtc = new DateTime(2026, 11, 15, 16, 30, 0, DateTimeKind.Utc);
        vm.UpdateTime(lateHanoiUtc);

        Assert.Equal("23:30", vm.HanoiTimeFormatted);
        Assert.Equal("01:30", vm.TokyoTimeFormatted);
        Assert.Equal("Ngày mai", vm.TokyoDayDelta);
    }

    [Fact]
    public void WorldClockTrio_TimeZoneFallback_SafelyReturnsOffsetWithoutCrashing()
    {
        var utc = new DateTime(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc);
        var fallbackOffset = TimeSpan.FromHours(7);

        var result = WorldClockTrioWidgetViewModel.GetZonedTime(
            "NonExistentTimeZone12345",
            "InvalidIanaZone/ABC",
            fallbackOffset,
            utc);

        Assert.Equal(utc + fallbackOffset, result);
    }

    [Fact]
    public void WorldClockTrio_GamingMode_FreezeAndDispose()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new WorldClockTrioWidgetViewModel(gaming);

        Assert.False(vm.IsFrozen);

        gaming.TriggerStateChange(true);
        Assert.True(vm.IsFrozen);

        gaming.TriggerStateChange(false);
        Assert.False(vm.IsFrozen);

        vm.Dispose();
        var ex = Record.Exception(() => vm.Dispose());
        Assert.Null(ex);
    }

    // =========================================================================
    // 3. WIDGET 4: SYSTEM MONITOR STANDBY VIEWMODEL TESTS
    // =========================================================================
    [Fact]
    public void SystemMonitorStandBy_LiveSampling_ProducesSensibleMetricsWithoutCrashing()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new SystemMonitorStandByWidgetViewModel(gaming);

        // Sample real Windows native APIs
        vm.SampleMetrics();

        Assert.True(vm.CpuPercent >= 0.0 && vm.CpuPercent <= 100.0);
        Assert.NotNull(vm.CpuPercentText);
        Assert.Contains("%", vm.CpuPercentText);

        Assert.True(vm.RamPercent >= 0.0 && vm.RamPercent <= 100.0);
        Assert.NotNull(vm.RamPercentText);
        Assert.Contains("%", vm.RamPercentText);
        Assert.NotNull(vm.RamDetailText);

        Assert.True(vm.AppMemoryMb >= 0.0);
        Assert.NotNull(vm.AppMemoryText);
        Assert.Contains("MB", vm.AppMemoryText);

        Assert.NotNull(vm.UptimeText);
        Assert.True(vm.IsAvailable);
        Assert.Contains("0% CPU READY", vm.StatusText);
    }

    [Fact]
    public void SystemMonitorStandBy_CustomSampleInjection_ClampsBoundsAccurately()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new SystemMonitorStandByWidgetViewModel(gaming);

        // Inject boundary out-of-range values: CPU -5% -> clamped 0%, RAM 120% -> clamped 100%
        vm.SampleMetrics(-5.0, 120.0, "16.0 / 16.0 GB", 42.8, "3d 12h 05m");

        Assert.Equal(0.0, vm.CpuPercent);
        Assert.Equal("0%", vm.CpuPercentText);

        Assert.Equal(100.0, vm.RamPercent);
        Assert.Equal("100%", vm.RamPercentText);
        Assert.Equal("16.0 / 16.0 GB", vm.RamDetailText);

        Assert.Equal(42.8, vm.AppMemoryMb, 1);
        Assert.Equal("42.8 MB", vm.AppMemoryText);
        Assert.Equal("3d 12h 05m", vm.UptimeText);
    }

    [Fact]
    public void SystemMonitorStandBy_GamingMode_FreezeAndDispose()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new SystemMonitorStandByWidgetViewModel(gaming);

        Assert.False(vm.IsFrozen);

        gaming.TriggerStateChange(true);
        Assert.True(vm.IsFrozen);

        gaming.TriggerStateChange(false);
        Assert.False(vm.IsFrozen);

        vm.Dispose();
        var ex = Record.Exception(() => vm.Dispose());
        Assert.Null(ex);
    }

    // =========================================================================
    // 4. XAML SPECIFICATION & PROHIBITED EFFECT SCAN
    // =========================================================================
    [Fact]
    public void WorldClockTrio_Xaml_AdheresToAuthenticDimensionsAndEffects()
    {
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        var slnDir = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", ".."));
        var xamlPath = Path.Combine(slnDir, "src", "OmniWidget.Packs", "Base", "Views", "WorldClockTrioWidgetView.xaml");

        Assert.True(File.Exists(xamlPath), $"XAML must exist at {xamlPath}");
        var content = File.ReadAllText(xamlPath);

        // Exact Large DIPs: 356 x 172
        Assert.Contains("Width=\"356\"", content);
        Assert.Contains("Height=\"172\"", content);

        // Prohibited effect scan
        Assert.DoesNotContain("DropShadowEffect", content);
        Assert.DoesNotContain("BlurEffect", content);
        Assert.DoesNotContain("BitmapEffect", content);
        Assert.DoesNotContain("RepeatBehavior=\"Forever\"", content);

        // Key branding and visual elements
        Assert.Contains("WORLD CLOCKS", content);
        Assert.Contains("LOCAL SYNC", content);
        Assert.Contains("HÀ NỘI", content);
        Assert.Contains("TOKYO", content);
        Assert.Contains("NEW YORK", content);
        Assert.Contains("HanoiHourAngle", content);
        Assert.Contains("HanoiMinuteAngle", content);
    }

    [Fact]
    public void SystemMonitorStandBy_Xaml_AdheresToAuthenticDimensionsAndEffects()
    {
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        var slnDir = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", ".."));
        var xamlPath = Path.Combine(slnDir, "src", "OmniWidget.Packs", "Base", "Views", "SystemMonitorStandByWidgetView.xaml");

        Assert.True(File.Exists(xamlPath), $"XAML must exist at {xamlPath}");
        var content = File.ReadAllText(xamlPath);

        // Exact Large DIPs: 356 x 172
        Assert.Contains("Width=\"356\"", content);
        Assert.Contains("Height=\"172\"", content);

        // Prohibited effect scan
        Assert.DoesNotContain("DropShadowEffect", content);
        Assert.DoesNotContain("BlurEffect", content);
        Assert.DoesNotContain("BitmapEffect", content);
        Assert.DoesNotContain("RepeatBehavior=\"Forever\"", content);

        // Header & Bento Metrics
        Assert.Contains("PC MASTER • LIVE", content);
        Assert.Contains("0% CPU GAMING READY", content);
        Assert.Contains("CPU", content);
        Assert.Contains("RAM", content);
        Assert.Contains("APP RAM", content);
        Assert.Contains("UPTIME", content);
    }

    // =========================================================================
    // 5. INTEGRATION: RESTORE PLANNER & DASHBOARD CATALOG
    // =========================================================================
    [Fact]
    public void WidgetRestorePlanner_SupportsBothPhase2WidgetIds()
    {
        Assert.True(WidgetRestorePlanner.IsSupported("omniwidget.base.worldclocktrio"));
        Assert.True(WidgetRestorePlanner.IsSupported("omniwidget.base.systemmonitor"));
        Assert.Contains("omniwidget.base.worldclocktrio", WidgetRestorePlanner.SupportedWidgetIds);
        Assert.Contains("omniwidget.base.systemmonitor", WidgetRestorePlanner.SupportedWidgetIds);
    }

    [Fact]
    public void WidgetRestorePlanner_RestoresSavedVisibleLayoutsForPhase2Widgets()
    {
        var layouts = new Dictionary<string, WidgetLayoutConfig>
        {
            ["omniwidget.base.worldclocktrio"] = new("omniwidget.base.worldclocktrio", 1000, 60, 356, 172, "DISPLAY1", false, true),
            ["omniwidget.base.systemmonitor"] = new("omniwidget.base.systemmonitor", 1000, 250, 356, 172, "DISPLAY1", false, true)
        };

        var restorePlan = WidgetRestorePlanner.PlanRestore(layouts);

        Assert.Contains("omniwidget.base.worldclocktrio", restorePlan);
        Assert.Contains("omniwidget.base.systemmonitor", restorePlan);
    }

    [Fact]
    public void DashboardViewModel_Catalog_ContainsBothPhase2WidgetsInBasePack()
    {
        var deadlinePath = Path.Combine(Path.GetTempPath(), $"deadlines_{Guid.NewGuid():N}.json");
        var schedulePath = Path.Combine(Path.GetTempPath(), $"schedule_{Guid.NewGuid():N}.json");

        try
        {
            var winManager = new TestWindowManager();
            var gaming = new FakeGamingModeService();
            var license = new StoreLicenseService(new OfflineLicenseCache());
            var trial = new TrialManager();
            var themeManager = new ThemeManager();
            var deadlineStorage = new DeadlineStorageService(deadlinePath);
            var scheduleStorage = new ScheduleStorageService(schedulePath);
            var makeover = new DesktopMakeoverService(winManager, themeManager);
            var startup = new StartupService();

            using var vm = new DashboardViewModel(
                winManager, gaming, license, trial, themeManager,
                deadlineStorage, scheduleStorage, makeover, startup);

            var basePack = vm.Packs.FirstOrDefault(p => p.PackId == StoreAddOnIds.BasePack);
            Assert.NotNull(basePack);

            var worldClock = basePack.Widgets.FirstOrDefault(w => w.WidgetId == "omniwidget.base.worldclocktrio");
            Assert.NotNull(worldClock);
            Assert.Equal("356 x 172 DIPs", worldClock.SizeText);
            Assert.True(worldClock.IsAvailable);
            Assert.Equal("Đồng Hồ Thế Giới Trio", worldClock.Name);

            var sysmon = basePack.Widgets.FirstOrDefault(w => w.WidgetId == "omniwidget.base.systemmonitor");
            Assert.NotNull(sysmon);
            Assert.Equal("356 x 172 DIPs", sysmon.SizeText);
            Assert.True(sysmon.IsAvailable);
            Assert.Equal("System Monitor StandBy", sysmon.Name);

            // Generic pack IsOpen refresh
            Assert.False(worldClock.IsOpen);
            Assert.False(sysmon.IsOpen);

            winManager.ShowWidget("omniwidget.base.worldclocktrio");
            Assert.True(worldClock.IsOpen);
            Assert.False(sysmon.IsOpen);

            winManager.ShowWidget("omniwidget.base.systemmonitor");
            Assert.True(worldClock.IsOpen);
            Assert.True(sysmon.IsOpen);

            winManager.HideWidget("omniwidget.base.worldclocktrio");
            Assert.False(worldClock.IsOpen);
            Assert.True(sysmon.IsOpen);

            // ShowAllWidgets automatic batch must NOT include the new phase 2 widgets
            winManager.HideAllWidgets();
            winManager.ShowAllWidgets();
            Assert.False(winManager.IsWidgetOpen("omniwidget.base.worldclocktrio"));
            Assert.False(winManager.IsWidgetOpen("omniwidget.base.systemmonitor"));
        }
        finally
        {
            if (File.Exists(deadlinePath)) File.Delete(deadlinePath);
            if (File.Exists(schedulePath)) File.Delete(schedulePath);
        }
    }
}
