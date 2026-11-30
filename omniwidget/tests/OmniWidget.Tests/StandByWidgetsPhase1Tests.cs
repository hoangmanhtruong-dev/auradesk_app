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

public class StandByWidgetsPhase1Tests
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
    public void StandByClockXLDefinition_HasExactSpecificationMetadata()
    {
        var def = new StandByClockXLDefinition();

        Assert.Equal("omniwidget.base.standbyclockxl", def.Id);
        Assert.Equal(StoreAddOnIds.BasePack, def.PackId);
        Assert.Equal("Đồng Hồ StandBy XL", def.DisplayName);
        Assert.False(string.IsNullOrWhiteSpace(def.Description));
        Assert.Equal(WidgetSize.Large, def.DefaultSize);
        Assert.Equal(WidgetSize.Large, def.SupportedSizes);
        Assert.Equal(typeof(StandByClockXLWidgetView), def.ViewType);
        Assert.Equal(typeof(StandByClockXLWidgetViewModel), def.ViewModelType);
        Assert.False(def.RequiresNetwork);
    }

    [Fact]
    public void StandByCalendarDefinition_HasExactSpecificationMetadata()
    {
        var def = new StandByCalendarDefinition();

        Assert.Equal("omniwidget.base.standbycalendar", def.Id);
        Assert.Equal(StoreAddOnIds.BasePack, def.PackId);
        Assert.Equal("Lịch Tháng StandBy", def.DisplayName);
        Assert.False(string.IsNullOrWhiteSpace(def.Description));
        Assert.Equal(WidgetSize.Large, def.DefaultSize);
        Assert.Equal(WidgetSize.Large, def.SupportedSizes);
        Assert.Equal(typeof(StandByCalendarWidgetView), def.ViewType);
        Assert.Equal(typeof(StandByCalendarWidgetViewModel), def.ViewModelType);
        Assert.False(def.RequiresNetwork);
    }

    [Fact]
    public void BasePackModule_ContainsBothStandByDefinitions()
    {
        var module = new BasePackModule();

        Assert.Contains(module.Widgets, w => w.Id == "omniwidget.base.standbyclockxl");
        Assert.Contains(module.Widgets, w => w.Id == "omniwidget.base.standbycalendar");
    }

    // =========================================================================
    // 2. WIDGET 1: STANDBY CLOCK XL VIEWMODEL TESTS
    // =========================================================================
    [Fact]
    public void StandByClockXL_DefaultState_Is24HourFormat()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new StandByClockXLWidgetViewModel(gaming);

        Assert.True(vm.Is24HourFormat);
        Assert.Equal("24H", vm.TimeFormatLabel);
        Assert.NotNull(vm.TimeHoursMinutes);
        Assert.NotNull(vm.TimeSeconds);
        Assert.NotNull(vm.DayOfWeek);
        Assert.NotNull(vm.FormattedDate);
    }

    [Fact]
    public void StandByClockXL_ToggleTimeFormat_SwitchesCorrectly()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new StandByClockXLWidgetViewModel(gaming);

        var afternoon = new DateTime(2026, 11, 15, 17, 30, 45);
        vm.UpdateTime(afternoon);

        Assert.Equal("17:30", vm.TimeHoursMinutes);
        Assert.Equal(":45", vm.TimeSeconds);
        Assert.Equal("24H", vm.TimeFormatLabel);
        Assert.Empty(vm.AmPmDesignator);

        // Toggle to 12H
        vm.ToggleTimeFormat();

        Assert.False(vm.Is24HourFormat);
        Assert.Equal("12H", vm.TimeFormatLabel);
        Assert.Equal("05:30", vm.TimeHoursMinutes);
        Assert.Equal(":45", vm.TimeSeconds);
        Assert.NotEmpty(vm.AmPmDesignator);

        // Toggle back to 24H
        vm.ToggleTimeFormat();

        Assert.True(vm.Is24HourFormat);
        Assert.Equal("24H", vm.TimeFormatLabel);
        Assert.Equal("17:30", vm.TimeHoursMinutes);
    }

    [Fact]
    public void StandByClockXL_UpdateTime_ProducesCapitalizedVietnameseLocale()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new StandByClockXLWidgetViewModel(gaming);

        // Nov 15, 2026 is Sunday (Chủ Nhật)
        var testDate = new DateTime(2026, 11, 15, 9, 5, 20);
        vm.UpdateTime(testDate);

        Assert.Equal("09:05", vm.TimeHoursMinutes);
        Assert.Equal(":20", vm.TimeSeconds);
        Assert.Equal(20, vm.SecondsProgress);
        Assert.Equal("Chủ Nhật", vm.DayOfWeek);
        Assert.Equal("15 tháng 11, 2026", vm.FormattedDate);
        Assert.Contains("Chủ Nhật, 15 tháng 11, 2026", vm.FullDateVietnamese);
    }

    [Fact]
    public void StandByClockXL_GamingMode_FreezeAndUnfreeze()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new StandByClockXLWidgetViewModel(gaming);

        Assert.False(vm.IsFrozen);

        gaming.TriggerStateChange(true);
        Assert.True(vm.IsFrozen);

        gaming.TriggerStateChange(false);
        Assert.False(vm.IsFrozen);
    }

    [Fact]
    public void StandByClockXL_Dispose_IsIdempotent()
    {
        var gaming = new FakeGamingModeService();
        var vm = new StandByClockXLWidgetViewModel(gaming);

        vm.Dispose();
        var ex = Record.Exception(() => vm.Dispose());
        Assert.Null(ex);
    }

    // =========================================================================
    // 3. WIDGET 2: LARGE STANDBY CALENDAR VIEWMODEL TESTS
    // =========================================================================
    [Fact]
    public void StandByCalendar_HasExactly42Cells()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new StandByCalendarWidgetViewModel(gaming);

        Assert.Equal(42, vm.DayCells.Count);
    }

    [Fact]
    public void StandByCalendar_InitialState_ReflectsToday()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new StandByCalendarWidgetViewModel(gaming);

        var today = DateTime.Today;
        Assert.Equal(today.Date, vm.SelectedDate.Date);
        Assert.Equal(today.Day.ToString(), vm.HeroDayNumber);
        Assert.True(vm.IsHeroToday);
        Assert.Equal("HÔM NAY", vm.HeroStatusTag);

        // One and only one cell in 42 cells has IsToday == true
        int todayCellCount = vm.DayCells.Count(c => c.IsToday);
        Assert.Equal(1, todayCellCount);

        var todayCell = vm.DayCells.First(c => c.IsToday);
        Assert.Equal(today.Date, todayCell.Date.Date);
        Assert.True(todayCell.IsSelected);
    }

    [Fact]
    public void StandByCalendar_PreviousAndNextMonthNavigation()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new StandByCalendarWidgetViewModel(gaming);

        var initialMonth = vm.CurrentMonth;

        // Act: Previous Month
        vm.PreviousMonthCommand.Execute(null);
        Assert.Equal(initialMonth.AddMonths(-1).Month, vm.CurrentMonth.Month);
        Assert.Equal(42, vm.DayCells.Count);

        // Act: Next Month twice
        vm.NextMonthCommand.Execute(null);
        vm.NextMonthCommand.Execute(null);
        Assert.Equal(initialMonth.AddMonths(1).Month, vm.CurrentMonth.Month);
        Assert.Equal(42, vm.DayCells.Count);

        // Act: GoToday
        vm.GoTodayCommand.Execute(null);
        Assert.Equal(DateTime.Today.Month, vm.CurrentMonth.Month);
        Assert.Equal(DateTime.Today.Year, vm.CurrentMonth.Year);
        Assert.True(vm.IsHeroToday);
    }

    [Fact]
    public void StandByCalendar_SelectCell_UpdatesSelectedDateAndHero()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new StandByCalendarWidgetViewModel(gaming);

        // Select the 10th cell
        var targetCell = vm.DayCells[10];
        vm.SelectCellCommand.Execute(targetCell);

        Assert.Equal(targetCell.Date.Date, vm.SelectedDate.Date);
        Assert.Equal(targetCell.DayNumber.ToString(), vm.HeroDayNumber);
        Assert.True(targetCell.IsSelected);

        if (targetCell.Date.Date == DateTime.Today.Date)
        {
            Assert.True(vm.IsHeroToday);
            Assert.Equal("HÔM NAY", vm.HeroStatusTag);
        }
        else
        {
            Assert.False(vm.IsHeroToday);
            Assert.Equal(targetCell.Date.ToString("dd/MM/yyyy"), vm.HeroStatusTag);
        }
    }

    [Fact]
    public void StandByCalendar_GamingMode_FreezeAndDispose()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new StandByCalendarWidgetViewModel(gaming);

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
    public void StandByClockXL_Xaml_AdheresToAuthenticDimensionsAndEffects()
    {
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        var slnDir = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", ".."));
        var xamlPath = Path.Combine(slnDir, "src", "OmniWidget.Packs", "Base", "Views", "StandByClockXLWidgetView.xaml");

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

        // Palette & Branding checks
        Assert.Contains("STANDBY • LIVE", content);
        Assert.Contains("{Binding TimeHoursMinutes}", content);
        Assert.Contains("{Binding TimeSeconds}", content);
        Assert.Contains("{Binding SecondsProgress}", content);
    }

    [Fact]
    public void StandByCalendar_Xaml_AdheresToAuthenticDimensionsAndEffects()
    {
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        var slnDir = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", ".."));
        var xamlPath = Path.Combine(slnDir, "src", "OmniWidget.Packs", "Base", "Views", "StandByCalendarWidgetView.xaml");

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

        // Vietnamese Day Headers: T2..CN
        Assert.Contains("T2", content);
        Assert.Contains("T3", content);
        Assert.Contains("T4", content);
        Assert.Contains("T5", content);
        Assert.Contains("T6", content);
        Assert.Contains("T7", content);
        Assert.Contains("CN", content);
    }

    [Fact]
    public void StandByTokens_Xaml_HasNoProhibitedEffects()
    {
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        var slnDir = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", ".."));
        var tokensPath = Path.Combine(slnDir, "src", "OmniWidget.UI", "Themes", "StandByWidgetTokens.xaml");

        Assert.True(File.Exists(tokensPath), $"Tokens must exist at {tokensPath}");
        var content = File.ReadAllText(tokensPath);

        Assert.DoesNotContain("DropShadowEffect", content);
        Assert.DoesNotContain("BlurEffect", content);
        Assert.DoesNotContain("BitmapEffect", content);
    }

    // =========================================================================
    // 5. INTEGRATION: MANAGER SUPPORTED IDS & CATALOG SOURCE
    // =========================================================================
    [Fact]
    public void WidgetRestorePlanner_SupportsBothNewWidgetIds()
    {
        Assert.True(WidgetRestorePlanner.IsSupported("omniwidget.base.standbyclockxl"));
        Assert.True(WidgetRestorePlanner.IsSupported("omniwidget.base.standbycalendar"));
        Assert.Contains("omniwidget.base.standbyclockxl", WidgetRestorePlanner.SupportedWidgetIds);
        Assert.Contains("omniwidget.base.standbycalendar", WidgetRestorePlanner.SupportedWidgetIds);
    }

    [Fact]
    public void WidgetRestorePlanner_RestoresSavedVisibleLayoutsForNewWidgets()
    {
        var layouts = new Dictionary<string, WidgetLayoutConfig>
        {
            ["omniwidget.base.standbyclockxl"] = new("omniwidget.base.standbyclockxl", 630, 60, 356, 172, "DISPLAY1", false, true),
            ["omniwidget.base.standbycalendar"] = new("omniwidget.base.standbycalendar", 630, 250, 356, 172, "DISPLAY1", false, true)
        };

        var restorePlan = WidgetRestorePlanner.PlanRestore(layouts);

        Assert.Contains("omniwidget.base.standbyclockxl", restorePlan);
        Assert.Contains("omniwidget.base.standbycalendar", restorePlan);
    }

    [Fact]
    public void DashboardViewModel_Catalog_ContainsBothNewWidgetsInBasePack()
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

            var clockXL = basePack.Widgets.FirstOrDefault(w => w.WidgetId == "omniwidget.base.standbyclockxl");
            Assert.NotNull(clockXL);
            Assert.Equal("356 x 172 DIPs", clockXL.SizeText);
            Assert.True(clockXL.IsAvailable);
            Assert.Equal("Đồng Hồ StandBy XL", clockXL.Name);

            var calXL = basePack.Widgets.FirstOrDefault(w => w.WidgetId == "omniwidget.base.standbycalendar");
            Assert.NotNull(calXL);
            Assert.Equal("356 x 172 DIPs", calXL.SizeText);
            Assert.True(calXL.IsAvailable);
            Assert.Equal("Lịch Tháng StandBy", calXL.Name);

            // Test generic pack IsOpen refresh
            Assert.False(clockXL.IsOpen);
            Assert.False(calXL.IsOpen);

            winManager.ShowWidget("omniwidget.base.standbyclockxl");
            Assert.True(clockXL.IsOpen);
            Assert.False(calXL.IsOpen);

            winManager.ShowWidget("omniwidget.base.standbycalendar");
            Assert.True(clockXL.IsOpen);
            Assert.True(calXL.IsOpen);

            winManager.HideWidget("omniwidget.base.standbyclockxl");
            Assert.False(clockXL.IsOpen);
            Assert.True(calXL.IsOpen);

            // ShowAllWidgets automatic batch must NOT include the new stand-by widgets
            winManager.HideAllWidgets();
            winManager.ShowAllWidgets();
            Assert.False(winManager.IsWidgetOpen("omniwidget.base.standbyclockxl"));
            Assert.False(winManager.IsWidgetOpen("omniwidget.base.standbycalendar"));
        }
        finally
        {
            if (File.Exists(deadlinePath)) File.Delete(deadlinePath);
            if (File.Exists(schedulePath)) File.Delete(schedulePath);
        }
    }
}
