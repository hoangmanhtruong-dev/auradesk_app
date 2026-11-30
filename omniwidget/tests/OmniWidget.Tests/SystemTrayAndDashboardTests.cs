using System;
using System.IO;
using System.Linq;
using OmniWidget.App.Services;
using OmniWidget.App.ViewModels;
using OmniWidget.Core.Models;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.Packs.StudyAndLocal.Services;
using OmniWidget.Store.Catalog;
using OmniWidget.Store.Licensing;
using OmniWidget.Store.Trial;
using OmniWidget.UI.Themes;
using Xunit;

namespace OmniWidget.Tests;

public class SystemTrayAndDashboardTests
{
    private class FakeWindowManager : IWidgetWindowManager
    {
        public HashSet<string> OpenWidgets { get; } = new();
        public bool AllGhostMode { get; set; }
        public event EventHandler? StateChanged;

        public bool IsWidgetOpen(string widgetId) => OpenWidgets.Contains(widgetId);
        public void ToggleWidget(string widgetId)
        {
            if (OpenWidgets.Contains(widgetId)) OpenWidgets.Remove(widgetId);
            else OpenWidgets.Add(widgetId);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ShowWidget(string widgetId)
        {
            OpenWidgets.Add(widgetId);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void HideWidget(string widgetId)
        {
            OpenWidgets.Remove(widgetId);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ToggleGhostMode(string widgetId) { }
        public void ToggleAllGhostMode() => AllGhostMode = !AllGhostMode;
        public bool IsGhostMode(string widgetId) => false;
        public void SetWidgetPosition(string widgetId, double left, double top) { }
        public void HideAllWidgets() => OpenWidgets.Clear();
        public void ShowAllWidgets()
        {
            OpenWidgets.Add("omniwidget.base.clock");
            OpenWidgets.Add("omniwidget.studylocal.lunarcalendar");
            OpenWidgets.Add("omniwidget.studylocal.deadline");
            OpenWidgets.Add("omniwidget.studylocal.schedule");
        }
        public void ToggleAllWidgets()
        {
            if (OpenWidgets.Count > 0) HideAllWidgets();
            else ShowAllWidgets();
        }
        public bool AreAnyWidgetsOpen() => OpenWidgets.Count > 0;
        public IReadOnlyCollection<string> GetOpenWidgetIds() => OpenWidgets.ToList();
        public IEnumerable<WidgetPosition> GetOtherWidgetPositions(string currentWidgetId) => Enumerable.Empty<WidgetPosition>();
        public void RestoreVisibleWidgetsOnStartup() { }
    }

    private class FakeGamingModeService : IGamingModeService
    {
        public bool IsFullscreenAppActive { get; set; }
        public event EventHandler<GamingModeEventArgs>? StateChanged { add { } remove { } }

        public void StartMonitoring() { }
        public void StopMonitoring() { }
        public void Dispose() { }
    }

    private class FakeStoreLicenseService : IStoreLicenseService
    {
        public Task<bool> IsPackPurchasedAsync(string addOnId) => Task.FromResult(true);
        public Task<bool> PurchasePackAsync(string addOnId) => Task.FromResult(true);
        public Task RefreshLicensesAsync() => Task.CompletedTask;
    }

    [Fact]
    public void SystemTrayManager_InitializeAndUpdateState_DoesNotCrash()
    {
        var winManager = new FakeWindowManager();
        var startupService = new StartupService("TestApp", @"Software\OmniWidgetTests\TrayRun", @"C:\test.exe");
        var themeManager = new ThemeManager();

        using var trayManager = new SystemTrayManager(winManager, startupService, themeManager);

        bool dashboardShown = false;
        bool exited = false;

        trayManager.Initialize(
            showDashboardAction: () => dashboardShown = true,
            exitAction: () => exited = true
        );

        trayManager.UpdateState();

        Assert.False(dashboardShown);
        Assert.False(exited);
    }

    [Fact]
    public void DashboardViewModel_NavigationAndThemeCommands_UpdateState()
    {
        string deadlinePath = Path.Combine(Path.GetTempPath(), $"deadlines_dash_{Guid.NewGuid():N}.json");
        string schedulePath = Path.Combine(Path.GetTempPath(), $"schedule_dash_{Guid.NewGuid():N}.json");

        try
        {
            var winManager = new FakeWindowManager();
            var gaming = new FakeGamingModeService();
            var license = new FakeStoreLicenseService();
            using var trial = new TrialManager();
            var themeManager = new ThemeManager();
            var deadlineStorage = new DeadlineStorageService(deadlinePath);
            var scheduleStorage = new ScheduleStorageService(schedulePath);
            var makeover = new DesktopMakeoverService(winManager, themeManager);
            var startup = new StartupService("TestApp", @"Software\OmniWidgetTests\DashRun", @"C:\test.exe");

            var vm = new DashboardViewModel(
                winManager, gaming, license, trial, themeManager,
                deadlineStorage, scheduleStorage, makeover, startup);

            // Test Navigation
            Assert.Equal(DashboardTab.ExplorePacks, vm.CurrentTab);
            vm.Navigate(DashboardTab.DataEditor);
            Assert.Equal(DashboardTab.DataEditor, vm.CurrentTab);
            vm.Navigate(DashboardTab.Makeover);
            Assert.Equal(DashboardTab.Makeover, vm.CurrentTab);

            // Test Theme Change
            vm.ChangeTheme(ThemeType.CyberpunkNeon);
            Assert.Equal(ThemeType.CyberpunkNeon, vm.CurrentTheme);
            Assert.Equal(ThemeType.CyberpunkNeon, themeManager.CurrentTheme);
        }
        finally
        {
            if (File.Exists(deadlinePath)) File.Delete(deadlinePath);
            if (File.Exists(schedulePath)) File.Delete(schedulePath);
        }
    }

    [Fact]
    public void DashboardViewModel_SaveDeadline_UpdatesStorageAndRealtimeList()
    {
        string deadlinePath = Path.Combine(Path.GetTempPath(), $"deadlines_dash_{Guid.NewGuid():N}.json");
        string schedulePath = Path.Combine(Path.GetTempPath(), $"schedule_dash_{Guid.NewGuid():N}.json");

        try
        {
            var winManager = new FakeWindowManager();
            var gaming = new FakeGamingModeService();
            var license = new FakeStoreLicenseService();
            using var trial = new TrialManager();
            var themeManager = new ThemeManager();
            var deadlineStorage = new DeadlineStorageService(deadlinePath);
            var scheduleStorage = new ScheduleStorageService(schedulePath);
            var makeover = new DesktopMakeoverService(winManager, themeManager);
            var startup = new StartupService("TestApp", @"Software\OmniWidgetTests\DashRun", @"C:\test.exe");

            var vm = new DashboardViewModel(
                winManager, gaming, license, trial, themeManager,
                deadlineStorage, scheduleStorage, makeover, startup);

            // Thêm Deadline mới qua form Dashboard
            vm.NewDeadline();
            vm.DeadlineTitle = "Tiểu Luận Kiến Trúc Máy Tính";
            vm.DeadlineSubject = "Hệ Thống Nhúng";
            vm.DeadlineDueDate = DateTime.Today.AddDays(5);
            vm.DeadlineDueHour = 22;
            vm.DeadlineDueMinute = 30;

            vm.SaveDeadline();

            Assert.True(vm.HasDeadlineSyncStatus);
            Assert.Contains("Đã lưu và đồng bộ tức thì", vm.DeadlineSyncStatus);

            // Kiểm tra file storage đã lưu đúng
            var reloaded = deadlineStorage.LoadDeadlines();
            Assert.Contains(reloaded, d => d.Title == "Tiểu Luận Kiến Trúc Máy Tính");
        }
        finally
        {
            if (File.Exists(deadlinePath)) File.Delete(deadlinePath);
            if (File.Exists(schedulePath)) File.Delete(schedulePath);
        }
    }

    [Fact]
    public void DashboardViewModel_SaveScheduleClass_UpdatesStorageAndDaySchedule()
    {
        string deadlinePath = Path.Combine(Path.GetTempPath(), $"deadlines_dash_{Guid.NewGuid():N}.json");
        string schedulePath = Path.Combine(Path.GetTempPath(), $"schedule_dash_{Guid.NewGuid():N}.json");

        try
        {
            var winManager = new FakeWindowManager();
            var gaming = new FakeGamingModeService();
            var license = new FakeStoreLicenseService();
            using var trial = new TrialManager();
            var themeManager = new ThemeManager();
            var deadlineStorage = new DeadlineStorageService(deadlinePath);
            var scheduleStorage = new ScheduleStorageService(schedulePath);
            var makeover = new DesktopMakeoverService(winManager, themeManager);
            var startup = new StartupService("TestApp", @"Software\OmniWidgetTests\DashRun", @"C:\test.exe");

            var vm = new DashboardViewModel(
                winManager, gaming, license, trial, themeManager,
                deadlineStorage, scheduleStorage, makeover, startup);

            // Chọn Thứ 4 (Wednesday) và thêm ca học mới
            vm.SelectScheduleDay(DayOfWeek.Wednesday);
            vm.NewClass();
            vm.ClassSubjectName = "Xử Lý Ngôn Ngữ Tự Nhiên";
            vm.ClassRoom = "C303";
            vm.ClassLecturer = "TS. Hoàng Nam";
            vm.ClassStartTime = "13:30";
            vm.ClassEndTime = "15:30";

            vm.SaveClass();

            Assert.True(vm.HasScheduleSyncStatus);
            Assert.Contains("Đã lưu và đồng bộ tức thì", vm.ScheduleSyncStatus);

            // Kiểm tra trong DayClasses của ViewModel
            Assert.Contains(vm.DayClasses, c => c.SubjectName == "Xử Lý Ngôn Ngữ Tự Nhiên");

            // Kiểm tra trong Storage
            var reloaded = scheduleStorage.LoadSchedule();
            Assert.Contains(reloaded, c => c.SubjectName == "Xử Lý Ngôn Ngữ Tự Nhiên" && c.DayOfWeek == DayOfWeek.Wednesday);
        }
        finally
        {
            if (File.Exists(deadlinePath)) File.Delete(deadlinePath);
            if (File.Exists(schedulePath)) File.Delete(schedulePath);
        }
    }

    [Fact]
    public void DashboardViewModel_SelectingDeadline_PopulatesFormAndEnablesEditing()
    {
        string deadlinePath = Path.Combine(Path.GetTempPath(), $"deadlines_sel_{Guid.NewGuid():N}.json");
        string schedulePath = Path.Combine(Path.GetTempPath(), $"schedule_sel_{Guid.NewGuid():N}.json");

        try
        {
            var winManager = new FakeWindowManager();
            var gaming = new FakeGamingModeService();
            var license = new FakeStoreLicenseService();
            using var trial = new TrialManager();
            var themeManager = new ThemeManager();
            var deadlineStorage = new DeadlineStorageService(deadlinePath);
            var scheduleStorage = new ScheduleStorageService(schedulePath);
            var makeover = new DesktopMakeoverService(winManager, themeManager);
            var startup = new StartupService("TestApp", @"Software\OmniWidgetTests\DashSel", @"C:\test.exe");

            var vm = new DashboardViewModel(
                winManager, gaming, license, trial, themeManager,
                deadlineStorage, scheduleStorage, makeover, startup);

            Assert.NotEmpty(vm.Deadlines);
            var first = vm.Deadlines[0];

            // Click chọn 1 deadline trong ListBox
            vm.SelectedDeadline = first;

            Assert.True(vm.IsEditingDeadline);
            Assert.Equal(first.Title, vm.DeadlineTitle);
            Assert.Equal(first.Subject, vm.DeadlineSubject);
            Assert.Equal(first.DueDate.Date, vm.DeadlineDueDate);
            Assert.Equal(first.DueDate.Hour, vm.DeadlineDueHour);
            Assert.Equal(first.DueDate.Minute, vm.DeadlineDueMinute);

            // Sửa tiêu đề và lưu lại
            int countBefore = vm.Deadlines.Count;
            vm.DeadlineTitle = "Tiêu đề đã chỉnh sửa";
            vm.SaveDeadline();

            // Phải cập nhật in-place, không được nhân bản (tăng count)
            Assert.Equal(countBefore, vm.Deadlines.Count);
            Assert.Equal("Tiêu đề đã chỉnh sửa", first.Title);
            Assert.Equal("Tiêu đề đã chỉnh sửa", vm.SelectedDeadline.Title);
        }
        finally
        {
            if (File.Exists(deadlinePath)) File.Delete(deadlinePath);
            if (File.Exists(schedulePath)) File.Delete(schedulePath);
        }
    }

    [Fact]
    public void DashboardViewModel_SelectingClass_PopulatesFormAndEnablesEditing()
    {
        string deadlinePath = Path.Combine(Path.GetTempPath(), $"deadlines_selc_{Guid.NewGuid():N}.json");
        string schedulePath = Path.Combine(Path.GetTempPath(), $"schedule_selc_{Guid.NewGuid():N}.json");

        try
        {
            var winManager = new FakeWindowManager();
            var gaming = new FakeGamingModeService();
            var license = new FakeStoreLicenseService();
            using var trial = new TrialManager();
            var themeManager = new ThemeManager();
            var deadlineStorage = new DeadlineStorageService(deadlinePath);
            var scheduleStorage = new ScheduleStorageService(schedulePath);
            var makeover = new DesktopMakeoverService(winManager, themeManager);
            var startup = new StartupService("TestApp", @"Software\OmniWidgetTests\DashSelC", @"C:\test.exe");

            var vm = new DashboardViewModel(
                winManager, gaming, license, trial, themeManager,
                deadlineStorage, scheduleStorage, makeover, startup);

            vm.SelectScheduleDay(DayOfWeek.Monday);
            Assert.NotEmpty(vm.DayClasses);
            var firstClass = vm.DayClasses[0];

            // Click chọn 1 ca học trong ListBox
            vm.SelectedClass = firstClass;

            Assert.True(vm.IsEditingClass);
            Assert.Equal(firstClass.SubjectName, vm.ClassSubjectName);
            Assert.Equal(firstClass.Room, vm.ClassRoom);
            Assert.Equal(firstClass.Lecturer, vm.ClassLecturer);
            Assert.Equal(firstClass.StartTime, vm.ClassStartTime);
            Assert.Equal(firstClass.EndTime, vm.ClassEndTime);

            // Sửa tên môn và lưu lại
            int countBefore = vm.DayClasses.Count;
            vm.ClassSubjectName = "Lập trình C# Nâng Cao";
            vm.SaveClass();

            Assert.Equal(countBefore, vm.DayClasses.Count);
            Assert.Equal("Lập trình C# Nâng Cao", firstClass.SubjectName);
            Assert.Equal("Lập trình C# Nâng Cao", vm.SelectedClass.SubjectName);
        }
        finally
        {
            if (File.Exists(deadlinePath)) File.Delete(deadlinePath);
            if (File.Exists(schedulePath)) File.Delete(schedulePath);
        }
    }

    [Fact]
    public void StorageServices_CanSaveAndLoadEmptyLists_WithoutResurrectingDefaults()
    {
        string deadlinePath = Path.Combine(Path.GetTempPath(), $"deadlines_empty_{Guid.NewGuid():N}.json");
        string schedulePath = Path.Combine(Path.GetTempPath(), $"schedule_empty_{Guid.NewGuid():N}.json");

        try
        {
            var deadlineStorage = new DeadlineStorageService(deadlinePath);
            var scheduleStorage = new ScheduleStorageService(schedulePath);

            // Lưu danh sách rỗng
            deadlineStorage.SaveDeadlines(new System.Collections.Generic.List<OmniWidget.Packs.StudyAndLocal.Models.DeadlineItem>());
            scheduleStorage.SaveSchedule(new System.Collections.Generic.List<OmniWidget.Packs.StudyAndLocal.Models.ScheduleClassItem>());

            // Đọc lại từ đĩa: Phải trả về rỗng, KHÔNG ĐƯỢC tự động hồi sinh default mẫu
            var loadedDeadlines = deadlineStorage.LoadDeadlines();
            var loadedSchedule = scheduleStorage.LoadSchedule();

            Assert.Empty(loadedDeadlines);
            Assert.Empty(loadedSchedule);
        }
        finally
        {
            if (File.Exists(deadlinePath)) File.Delete(deadlinePath);
            if (File.Exists(schedulePath)) File.Delete(schedulePath);
        }
    }

    [Fact]
    public void DashboardViewModel_PackCardWidgets_TracksOpenStates()
    {
        string deadlinePath = Path.Combine(Path.GetTempPath(), $"deadlines_packs_{Guid.NewGuid():N}.json");
        string schedulePath = Path.Combine(Path.GetTempPath(), $"schedule_packs_{Guid.NewGuid():N}.json");

        try
        {
            var winManager = new FakeWindowManager();
            var gaming = new FakeGamingModeService();
            var license = new FakeStoreLicenseService();
            using var trial = new TrialManager();
            var themeManager = new ThemeManager();
            var deadlineStorage = new DeadlineStorageService(deadlinePath);
            var scheduleStorage = new ScheduleStorageService(schedulePath);
            var makeover = new DesktopMakeoverService(winManager, themeManager);
            var startup = new StartupService("TestApp", @"Software\OmniWidgetTests\DashPacks", @"C:\test.exe");

            var vm = new DashboardViewModel(
                winManager, gaming, license, trial, themeManager,
                deadlineStorage, scheduleStorage, makeover, startup);

            // Ban đầu widget clock chưa mở
            var basePack = vm.Packs.First(p => p.PackId == StoreAddOnIds.BasePack);
            var clockItem = basePack.Widgets.First(w => w.WidgetId == "omniwidget.base.clock");
            Assert.False(clockItem.IsOpen);

            // Bật widget clock
            vm.ToggleWidget("omniwidget.base.clock");
            Assert.True(clockItem.IsOpen);

            // Tắt widget clock
            vm.ToggleWidget("omniwidget.base.clock");
            Assert.False(clockItem.IsOpen);
        }
        finally
        {
            if (File.Exists(deadlinePath)) File.Delete(deadlinePath);
            if (File.Exists(schedulePath)) File.Delete(schedulePath);
        }
    }
}
