using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using OmniWidget.App;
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

public class DashboardLifetimeTests
{
    private class FakeDashboardWindow : IDashboardWindow
    {
        public WindowState WindowState { get; set; } = WindowState.Normal;
        public int ShowCallCount { get; private set; }
        public int ActivateCallCount { get; private set; }
        public int CloseCallCount { get; private set; }
        public int BringToForegroundCallCount { get; private set; }

        public event EventHandler? Closed;

        public void Show() => ShowCallCount++;
        public bool Activate()
        {
            ActivateCallCount++;
            return true;
        }

        public void Close()
        {
            CloseCallCount++;
            Closed?.Invoke(this, EventArgs.Empty);
        }

        public void BringToForeground() => BringToForegroundCallCount++;

        public void SimulateUserClose()
        {
            Closed?.Invoke(this, EventArgs.Empty);
        }
    }

    private class TestGamingModeService : IGamingModeService
    {
        public bool IsFullscreenAppActive { get; set; }
        public event EventHandler<GamingModeEventArgs>? StateChanged;

        public void RaiseStateChanged(bool isFullscreen)
        {
            IsFullscreenAppActive = isFullscreen;
            StateChanged?.Invoke(this, new GamingModeEventArgs(isFullscreen));
        }

        public void StartMonitoring() { }
        public void StopMonitoring() { }
        public void Dispose() { }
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
        public void ToggleAllWidgets()
        {
            if (OpenWidgets.Count > 0) HideAllWidgets();
            else ShowAllWidgets();
            RaiseStateChanged();
        }
        public bool AreAnyWidgetsOpen() => OpenWidgets.Count > 0;
        public IReadOnlyCollection<string> GetOpenWidgetIds() => OpenWidgets.ToList();
        public IEnumerable<WidgetPosition> GetOtherWidgetPositions(string currentWidgetId) => Enumerable.Empty<WidgetPosition>();
        public void RestoreVisibleWidgetsOnStartup() { }
    }

    private class TestStoreLicenseService : IStoreLicenseService
    {
        public Task<bool> IsPackPurchasedAsync(string addOnId) => Task.FromResult(true);
        public Task<bool> PurchasePackAsync(string addOnId) => Task.FromResult(true);
        public Task RefreshLicensesAsync() => Task.CompletedTask;
    }

    private class SubscriptionSpyGamingModeService : IGamingModeService
    {
        public int SubscriberCount { get; private set; }
        public bool IsFullscreenAppActive { get; set; }

        private EventHandler<GamingModeEventArgs>? _stateChanged;
        public event EventHandler<GamingModeEventArgs>? StateChanged
        {
            add
            {
                _stateChanged += value;
                SubscriberCount++;
            }
            remove
            {
                _stateChanged -= value;
                SubscriberCount--;
            }
        }

        public void StartMonitoring() { }
        public void StopMonitoring() { }
        public void Dispose() { }
    }

    private class SubscriptionSpyWindowManager : IWidgetWindowManager
    {
        public int SubscriberCount { get; private set; }
        private EventHandler? _stateChanged;
        public event EventHandler? StateChanged
        {
            add
            {
                _stateChanged += value;
                SubscriberCount++;
            }
            remove
            {
                _stateChanged -= value;
                SubscriberCount--;
            }
        }

        public bool IsWidgetOpen(string widgetId) => false;
        public void ToggleWidget(string widgetId) { }
        public void ShowWidget(string widgetId) { }
        public void HideWidget(string widgetId) { }
        public void ToggleGhostMode(string widgetId) { }
        public void ToggleAllGhostMode() { }
        public bool IsGhostMode(string widgetId) => false;
        public void SetWidgetPosition(string widgetId, double left, double top) { }
        public void HideAllWidgets() { }
        public void ShowAllWidgets() { }
        public void ToggleAllWidgets() { }
        public bool AreAnyWidgetsOpen() => false;
        public IReadOnlyCollection<string> GetOpenWidgetIds() => Array.Empty<string>();
        public IEnumerable<WidgetPosition> GetOtherWidgetPositions(string currentWidgetId) => Enumerable.Empty<WidgetPosition>();
        public void RestoreVisibleWidgetsOnStartup() { }
    }

    private class SubscriptionSpyThemeManager : IThemeManager
    {
        private readonly ThemeManager _inner = new();
        public int SubscriberCount { get; private set; }

        public ThemeType CurrentTheme
        {
            get => _inner.CurrentTheme;
            set => _inner.CurrentTheme = value;
        }

        public ThemeColors GetCurrentColors() => _inner.GetCurrentColors();
        public void ApplyChameleonAccent(OmniWidget.Core.Chameleon.ChameleonPalette palette) => _inner.ApplyChameleonAccent(palette);

        private EventHandler? _themeChanged;
        public event EventHandler? ThemeChanged
        {
            add
            {
                _themeChanged += value;
                SubscriberCount++;
            }
            remove
            {
                _themeChanged -= value;
                SubscriberCount--;
            }
        }
    }

    [Fact]
    public void DashboardViewModel_NamedHandlers_AreExplicitlySubscribedAndUnsubscribedOnDispose()
    {
        string deadlinePath = Path.Combine(Path.GetTempPath(), $"deadlines_spy_{Guid.NewGuid():N}.json");
        string schedulePath = Path.Combine(Path.GetTempPath(), $"schedule_spy_{Guid.NewGuid():N}.json");

        try
        {
            var winManager = new SubscriptionSpyWindowManager();
            var gaming = new SubscriptionSpyGamingModeService();
            var license = new TestStoreLicenseService();
            using var trial = new TrialManager();
            var themeManager = new SubscriptionSpyThemeManager();
            var deadlineStorage = new DeadlineStorageService(deadlinePath);
            var scheduleStorage = new ScheduleStorageService(schedulePath);
            var makeover = new DesktopMakeoverService(winManager, themeManager);
            var startup = new StartupService("TestApp", @"Software\OmniWidgetTests\SpyRun", @"C:\test.exe");

            // Before creation, no subscribers
            Assert.Equal(0, gaming.SubscriberCount);
            Assert.Equal(0, winManager.SubscriberCount);
            Assert.Equal(0, themeManager.SubscriberCount);

            var vm = new DashboardViewModel(
                winManager, gaming, license, trial, themeManager,
                deadlineStorage, scheduleStorage, makeover, startup);

            // Upon construction, all 3 named handlers must be subscribed
            Assert.Equal(1, gaming.SubscriberCount);
            Assert.Equal(1, winManager.SubscriberCount);
            Assert.Equal(1, themeManager.SubscriberCount);

            // Dispose ViewModel
            vm.Dispose();

            // After Dispose, all 3 subscriptions must be detached (unsubscribed)
            Assert.Equal(0, gaming.SubscriberCount);
            Assert.Equal(0, winManager.SubscriberCount);
            Assert.Equal(0, themeManager.SubscriberCount);

            // Call Dispose again (idempotent): subscriber count should remain 0
            vm.Dispose();
            Assert.Equal(0, gaming.SubscriberCount);
            Assert.Equal(0, winManager.SubscriberCount);
            Assert.Equal(0, themeManager.SubscriberCount);
        }
        finally
        {
            if (File.Exists(deadlinePath)) File.Delete(deadlinePath);
            if (File.Exists(schedulePath)) File.Delete(schedulePath);
        }
    }

    [Fact]
    public void DashboardViewModel_Dispose_UnsubscribesFromEventsAndIsIdempotent()
    {
        string deadlinePath = Path.Combine(Path.GetTempPath(), $"deadlines_life_{Guid.NewGuid():N}.json");
        string schedulePath = Path.Combine(Path.GetTempPath(), $"schedule_life_{Guid.NewGuid():N}.json");

        try
        {
            var winManager = new TestWindowManager();
            var gaming = new TestGamingModeService();
            var license = new TestStoreLicenseService();
            using var trial = new TrialManager();
            var themeManager = new ThemeManager();
            var deadlineStorage = new DeadlineStorageService(deadlinePath);
            var scheduleStorage = new ScheduleStorageService(schedulePath);
            var makeover = new DesktopMakeoverService(winManager, themeManager);
            var startup = new StartupService("TestApp", @"Software\OmniWidgetTests\LifeRun", @"C:\test.exe");

            var vm = new DashboardViewModel(
                winManager, gaming, license, trial, themeManager,
                deadlineStorage, scheduleStorage, makeover, startup);

            // 1. Ban đầu sự kiện kích hoạt ViewModel phản hồi bình thường
            Assert.False(vm.IsGamingModeActive);
            gaming.RaiseStateChanged(true);
            Assert.True(vm.IsGamingModeActive);

            Assert.Equal(ThemeType.FluentModern, vm.CurrentTheme);
            themeManager.CurrentTheme = ThemeType.CyberpunkNeon;
            Assert.Equal(ThemeType.CyberpunkNeon, vm.CurrentTheme);

            Assert.Equal(0, vm.ActiveWidgetsCount);
            winManager.ShowWidget("omniwidget.base.clock");
            Assert.Equal(1, vm.ActiveWidgetsCount);

            // 2. Thực hiện Dispose()
            vm.Dispose();

            // 3. Kiểm tra tính Idempotent: Gọi Dispose() lần thứ hai không gây lỗi
            var ex = Record.Exception(() => vm.Dispose());
            Assert.Null(ex);

            // 4. Bắn sự kiện từ các Singletons: ViewModel đã dispose KHÔNG được nhận sự kiện nữa
            gaming.RaiseStateChanged(false);
            // Giá trị vẫn giữ nguyên trạng thái trước khi Dispose, không bị cập nhật theo service
            Assert.True(vm.IsGamingModeActive);

            themeManager.CurrentTheme = ThemeType.MinimalistMono;
            Assert.Equal(ThemeType.CyberpunkNeon, vm.CurrentTheme);

            winManager.ShowWidget("omniwidget.studylocal.lunarcalendar");
            Assert.Equal(1, vm.ActiveWidgetsCount);

            // 5. Các danh sách dữ liệu trong ViewModel được dọn dẹp sạch sẽ
            Assert.Empty(vm.Packs);
            Assert.Empty(vm.Deadlines);
            Assert.Empty(vm.DayClasses);
            Assert.Empty(vm.MakeoverPresets);
        }
        finally
        {
            if (File.Exists(deadlinePath)) File.Delete(deadlinePath);
            if (File.Exists(schedulePath)) File.Delete(schedulePath);
        }
    }

    [Fact]
    public void DashboardCoordinator_ShowOrActivate_LazilyCreatesFreshWindow_WhenNoneOpen()
    {
        int factoryCalls = 0;
        FakeDashboardWindow? createdWindow = null;
        IDashboardWindow? recordedMainWindow = null;

        var coordinator = new DashboardCoordinator(
            windowFactory: () =>
            {
                factoryCalls++;
                createdWindow = new FakeDashboardWindow();
                return createdWindow;
            },
            setMainWindow: win => recordedMainWindow = win
        );

        Assert.False(coordinator.IsDashboardOpen);
        Assert.Null(coordinator.CurrentWindow);
        Assert.Equal(0, factoryCalls);

        coordinator.ShowOrActivateDashboard();

        Assert.True(coordinator.IsDashboardOpen);
        Assert.NotNull(coordinator.CurrentWindow);
        Assert.Same(createdWindow, coordinator.CurrentWindow);
        Assert.Same(createdWindow, recordedMainWindow);
        Assert.Equal(1, factoryCalls);
        Assert.Equal(1, createdWindow!.ShowCallCount);
        Assert.Equal(1, createdWindow.ActivateCallCount);
        Assert.Equal(1, createdWindow.BringToForegroundCallCount);
    }

    [Fact]
    public void DashboardCoordinator_ShowOrActivate_ReusesAndRestoresExistingWindow_WhenAlreadyOpen()
    {
        int factoryCalls = 0;
        FakeDashboardWindow? windowInstance = null;

        var coordinator = new DashboardCoordinator(
            windowFactory: () =>
            {
                factoryCalls++;
                windowInstance = new FakeDashboardWindow();
                return windowInstance;
            }
        );

        coordinator.ShowOrActivateDashboard();
        Assert.Equal(1, factoryCalls);
        Assert.NotNull(windowInstance);

        // Giả lập người dùng thu nhỏ Dashboard
        windowInstance!.WindowState = WindowState.Minimized;

        // Gọi Show lại khi window đang mở: Không được tạo cửa sổ mới, phải phục hồi WindowState.Normal
        coordinator.ShowOrActivateDashboard();

        Assert.Equal(1, factoryCalls); // Vẫn chỉ là 1 lần tạo
        Assert.Equal(WindowState.Normal, windowInstance.WindowState);
        Assert.Equal(2, windowInstance.ShowCallCount);
        Assert.Equal(2, windowInstance.ActivateCallCount);
        Assert.Equal(2, windowInstance.BringToForegroundCallCount);
    }

    [Fact]
    public void DashboardCoordinator_WhenWindowClosedByUser_ClearsReference_AllowsRecreationOnNextShow()
    {
        int factoryCalls = 0;
        var windows = new List<FakeDashboardWindow>();
        IDashboardWindow? recordedMainWindow = null;

        var coordinator = new DashboardCoordinator(
            windowFactory: () =>
            {
                factoryCalls++;
                var w = new FakeDashboardWindow();
                windows.Add(w);
                return w;
            },
            setMainWindow: win => recordedMainWindow = win
        );

        coordinator.ShowOrActivateDashboard();
        Assert.Equal(1, factoryCalls);
        Assert.True(coordinator.IsDashboardOpen);
        Assert.Same(windows[0], recordedMainWindow);

        // Giả lập người dùng nhấn dấu 'X' đóng cửa sổ
        windows[0].SimulateUserClose();

        Assert.False(coordinator.IsDashboardOpen);
        Assert.Null(coordinator.CurrentWindow);
        Assert.Null(recordedMainWindow);

        // Nhấn Mở Dashboard từ Tray: Phải tạo ra một window mới hoàn toàn
        coordinator.ShowOrActivateDashboard();

        Assert.Equal(2, factoryCalls);
        Assert.True(coordinator.IsDashboardOpen);
        Assert.NotSame(windows[0], windows[1]);
        Assert.Same(windows[1], coordinator.CurrentWindow);
        Assert.Same(windows[1], recordedMainWindow);
    }

    [Fact]
    public void DashboardCoordinator_CloseDashboard_ClosesActiveWindowAndClearsState()
    {
        FakeDashboardWindow? windowInstance = null;
        IDashboardWindow? recordedMainWindow = null;

        var coordinator = new DashboardCoordinator(
            windowFactory: () =>
            {
                windowInstance = new FakeDashboardWindow();
                return windowInstance;
            },
            setMainWindow: win => recordedMainWindow = win
        );

        coordinator.ShowOrActivateDashboard();
        Assert.True(coordinator.IsDashboardOpen);
        Assert.NotNull(windowInstance);

        coordinator.CloseDashboard();

        Assert.False(coordinator.IsDashboardOpen);
        Assert.Null(coordinator.CurrentWindow);
        Assert.Null(recordedMainWindow);
        Assert.Equal(1, windowInstance!.CloseCallCount);

        // Gọi Close lần nữa khi không có window nào mở: An toàn, không ném lỗi
        var ex = Record.Exception(() => coordinator.CloseDashboard());
        Assert.Null(ex);
    }

    [Fact]
    public void DashboardCoordinator_ReentrancyGuard_PreventsRecursiveCreation()
    {
        int factoryCalls = 0;
        DashboardCoordinator? coordinator = null;

        coordinator = new DashboardCoordinator(
            windowFactory: () =>
            {
                factoryCalls++;
                // Cố tình gọi re-entrancy ngay trong lúc windowFactory đang chạy
                coordinator!.ShowOrActivateDashboard();
                return new FakeDashboardWindow();
            }
        );

        coordinator.ShowOrActivateDashboard();

        // Guard _isOpening phải ngăn chặn việc gọi lặp vô tận
        Assert.Equal(1, factoryCalls);
        Assert.True(coordinator.IsDashboardOpen);
    }

    [Fact]
    public void App_DisposeServices_IsIdempotent()
    {
        // Kiểm tra hàm DisposeServices của App chạy an toàn và không throw khi gọi nhiều lần
        var ex1 = Record.Exception(() => OmniWidget.App.App.DisposeServices());
        Assert.Null(ex1);

        var ex2 = Record.Exception(() => OmniWidget.App.App.DisposeServices());
        Assert.Null(ex2);
    }
}
