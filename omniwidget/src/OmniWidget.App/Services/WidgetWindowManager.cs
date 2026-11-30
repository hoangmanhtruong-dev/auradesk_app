using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using OmniWidget.Core.Input;
using OmniWidget.Core.Models;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.Core.Snapping;
using OmniWidget.Core.Storage;
using OmniWidget.Core.Windowing;
using OmniWidget.Packs.Base.ViewModels;
using OmniWidget.Packs.Base.Views;
using OmniWidget.Packs.Productivity.ViewModels;
using OmniWidget.Packs.Productivity.Views;
using OmniWidget.Packs.PCMaster.ViewModels;
using OmniWidget.Packs.PCMaster.Views;
using OmniWidget.Packs.StudyAndLocal.Services;
using OmniWidget.Packs.StudyAndLocal.ViewModels;
using OmniWidget.Packs.StudyAndLocal.Views;
using OmniWidget.UI.Controls;
using OmniWidget.UI.Themes;

namespace OmniWidget.App.Services;

public interface IWidgetWindowManager
{
    bool IsWidgetOpen(string widgetId);
    void ToggleWidget(string widgetId);
    void ShowWidget(string widgetId);
    void HideWidget(string widgetId);
    void ToggleGhostMode(string widgetId);
    void ToggleAllGhostMode();
    bool IsGhostMode(string widgetId);
    void SetWidgetPosition(string widgetId, double left, double top);
    void HideAllWidgets();
    void ShowAllWidgets();
    void ToggleAllWidgets();
    bool AreAnyWidgetsOpen();
    IReadOnlyCollection<string> GetOpenWidgetIds();
    IEnumerable<WidgetPosition> GetOtherWidgetPositions(string currentWidgetId);
    void RestoreVisibleWidgetsOnStartup();
    event EventHandler? StateChanged;
}

public class WidgetWindowManager : IWidgetWindowManager
{
    private readonly IServiceProvider _services;
    private readonly IWindowService _windowService;
    private readonly ISnappingEngine _snappingEngine;
    private readonly IWidgetStorageService _storageService;
    private readonly IGlobalShortcutService _shortcutService;
    private readonly IGamingModeService _gamingModeService;
    private readonly IWidgetPerformanceProfiler? _profiler;
    private readonly IThemeManager? _themeManager;

    private readonly Dictionary<string, BaseWidgetWindow> _openWindows = new();
    private readonly HashSet<string> _closingWidgetIds = new();
    private readonly List<string> _lastOpenWidgetIds = new();

    private static readonly HashSet<string> SupportedWidgetIds = new(StringComparer.OrdinalIgnoreCase)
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

    private static readonly string[] StartupWidgetOrder = new[]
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

    public event EventHandler? StateChanged;

    public WidgetWindowManager(
        IServiceProvider services,
        IWindowService windowService,
        ISnappingEngine snappingEngine,
        IWidgetStorageService storageService,
        IGlobalShortcutService shortcutService,
        IGamingModeService gamingModeService,
        IWidgetPerformanceProfiler? profiler = null,
        IThemeManager? themeManager = null)
    {
        _services = services;
        _windowService = windowService;
        _snappingEngine = snappingEngine;
        _storageService = storageService;
        _shortcutService = shortcutService;
        _gamingModeService = gamingModeService;
        _profiler = profiler;
        _themeManager = themeManager;

        // Đăng ký nhận thông điệp phím tắt toàn cục Ctrl + Alt + W để toggle Ghost Mode cho toàn bộ widgets
        _shortcutService.GhostModeToggleRequested += (_, _) => ToggleAllGhostMode();
    }

    public bool IsWidgetOpen(string widgetId) => _openWindows.ContainsKey(widgetId);

    public bool IsGhostMode(string widgetId)
    {
        return _openWindows.TryGetValue(widgetId, out var win) && win.IsGhostMode;
    }

    public void ToggleWidget(string widgetId)
    {
        if (IsWidgetOpen(widgetId))
        {
            HideWidget(widgetId);
        }
        else
        {
            ShowWidget(widgetId);
        }
    }

    public void ShowWidget(string widgetId)
    {
        if (_openWindows.ContainsKey(widgetId)) return;

        bool isSupported = SupportedWidgetIds.Contains(widgetId);
        WidgetPerformanceSnapshot beforeSnapshot = default;
        Stopwatch? stopwatch = null;

        if (isSupported && _profiler != null)
        {
            try
            {
                beforeSnapshot = _profiler.CaptureSnapshot();
                stopwatch = Stopwatch.StartNew();
            }
            catch
            {
                // Swallow profiler failure
            }
        }

        BaseWidgetWindow? window = null;

        if (widgetId == "omniwidget.base.clock")
        {
            window = new BaseWidgetWindow(
                widgetId: "omniwidget.base.clock",
                sizeCategory: WidgetSize.Medium,
                windowService: _windowService,
                snappingEngine: _snappingEngine,
                storageService: _storageService,
                shortcutService: _shortcutService,
                themeManager: _themeManager
            );

            var vm = new DigitalClockWidgetViewModel(_gamingModeService);
            var view = new DigitalClockWidgetView { DataContext = vm };
            window.Content = view;

            var layout = _storageService.GetLayout(widgetId);
            if (layout == null)
            {
                window.Left = 60;
                window.Top = 60;
            }
        }
        else if (widgetId == "omniwidget.studylocal.lunarcalendar")
        {
            window = new BaseWidgetWindow(
                widgetId: "omniwidget.studylocal.lunarcalendar",
                sizeCategory: WidgetSize.MediumSquare,
                windowService: _windowService,
                snappingEngine: _snappingEngine,
                storageService: _storageService,
                shortcutService: _shortcutService,
                themeManager: _themeManager
            );

            var vm = new LunarCalendarWidgetViewModel(_gamingModeService);
            var view = new LunarCalendarWidgetView { DataContext = vm };
            window.Content = view;

            var layout = _storageService.GetLayout(widgetId);
            if (layout == null)
            {
                window.Left = 60;
                window.Top = 160;
            }
        }
        else if (widgetId == "omniwidget.studylocal.deadline")
        {
            window = new BaseWidgetWindow(
                widgetId: "omniwidget.studylocal.deadline",
                sizeCategory: WidgetSize.Medium,
                windowService: _windowService,
                snappingEngine: _snappingEngine,
                storageService: _storageService,
                shortcutService: _shortcutService,
                themeManager: _themeManager
            );

            var deadlineStorage = _services.GetService<IDeadlineStorageService>();
            var vm = new DeadlineCountdownWidgetViewModel(_gamingModeService, deadlineStorage);
            var view = new DeadlineCountdownWidgetView { DataContext = vm };
            window.Content = view;

            var layout = _storageService.GetLayout(widgetId);
            if (layout == null)
            {
                window.Left = 250;
                window.Top = 60;
            }
        }
        else if (widgetId == "omniwidget.studylocal.schedule")
        {
            window = new BaseWidgetWindow(
                widgetId: "omniwidget.studylocal.schedule",
                sizeCategory: WidgetSize.Large,
                windowService: _windowService,
                snappingEngine: _snappingEngine,
                storageService: _storageService,
                shortcutService: _shortcutService,
                themeManager: _themeManager
            );

            var scheduleStorage = _services.GetService<IScheduleStorageService>();
            var vm = new StudentScheduleWidgetViewModel(_gamingModeService, scheduleStorage);
            var view = new StudentScheduleWidgetView { DataContext = vm };
            window.Content = view;

            var layout = _storageService.GetLayout(widgetId);
            if (layout == null)
            {
                window.Left = 250;
                window.Top = 160;
            }
        }
        else if (widgetId == "omniwidget.base.standbyclockxl")
        {
            window = new BaseWidgetWindow(
                widgetId: "omniwidget.base.standbyclockxl",
                sizeCategory: WidgetSize.Large,
                windowService: _windowService,
                snappingEngine: _snappingEngine,
                storageService: _storageService,
                shortcutService: _shortcutService,
                themeManager: _themeManager
            );

            var vm = _services.GetService<StandByClockXLWidgetViewModel>() 
                     ?? new StandByClockXLWidgetViewModel(_gamingModeService);
            var view = _services.GetService<StandByClockXLWidgetView>() 
                       ?? new StandByClockXLWidgetView();
            view.DataContext = vm;
            window.Content = view;

            var layout = _storageService.GetLayout(widgetId);
            if (layout == null)
            {
                window.Left = 630;
                window.Top = 60;
            }
        }
        else if (widgetId == "omniwidget.base.standbycalendar")
        {
            window = new BaseWidgetWindow(
                widgetId: "omniwidget.base.standbycalendar",
                sizeCategory: WidgetSize.Large,
                windowService: _windowService,
                snappingEngine: _snappingEngine,
                storageService: _storageService,
                shortcutService: _shortcutService,
                themeManager: _themeManager
            );

            var vm = _services.GetService<StandByCalendarWidgetViewModel>() 
                     ?? new StandByCalendarWidgetViewModel(_gamingModeService);
            var view = _services.GetService<StandByCalendarWidgetView>() 
                       ?? new StandByCalendarWidgetView();
            view.DataContext = vm;
            window.Content = view;

            var layout = _storageService.GetLayout(widgetId);
            if (layout == null)
            {
                window.Left = 630;
                window.Top = 250;
            }
        }
        else if (widgetId == "omniwidget.base.worldclocktrio")
        {
            window = new BaseWidgetWindow(
                widgetId: "omniwidget.base.worldclocktrio",
                sizeCategory: WidgetSize.Large,
                windowService: _windowService,
                snappingEngine: _snappingEngine,
                storageService: _storageService,
                shortcutService: _shortcutService,
                themeManager: _themeManager
            );

            var vm = _services.GetService<WorldClockTrioWidgetViewModel>() 
                     ?? new WorldClockTrioWidgetViewModel(_gamingModeService);
            var view = _services.GetService<WorldClockTrioWidgetView>() 
                       ?? new WorldClockTrioWidgetView();
            view.DataContext = vm;
            window.Content = view;

            var layout = _storageService.GetLayout(widgetId);
            if (layout == null)
            {
                window.Left = 1000;
                window.Top = 60;
            }
        }
        else if (widgetId == "omniwidget.base.systemmonitor")
        {
            window = new BaseWidgetWindow(
                widgetId: "omniwidget.base.systemmonitor",
                sizeCategory: WidgetSize.Large,
                windowService: _windowService,
                snappingEngine: _snappingEngine,
                storageService: _storageService,
                shortcutService: _shortcutService,
                themeManager: _themeManager
            );

            var vm = _services.GetService<SystemMonitorStandByWidgetViewModel>() 
                     ?? new SystemMonitorStandByWidgetViewModel(_gamingModeService);
            var view = _services.GetService<SystemMonitorStandByWidgetView>() 
                       ?? new SystemMonitorStandByWidgetView();
            view.DataContext = vm;
            window.Content = view;

            var layout = _storageService.GetLayout(widgetId);
            if (layout == null)
            {
                window.Left = 1000;
                window.Top = 250;
            }
        }
        else if (widgetId == "omniwidget.base.notes")
        {
            window = new BaseWidgetWindow(
                widgetId: "omniwidget.base.notes",
                sizeCategory: WidgetSize.MediumSquare,
                windowService: _windowService,
                snappingEngine: _snappingEngine,
                storageService: _storageService,
                shortcutService: _shortcutService,
                themeManager: _themeManager
            );

            var vm = _services.GetService<StickyNotesWidgetViewModel>() 
                     ?? new StickyNotesWidgetViewModel(_gamingModeService);
            var view = _services.GetService<StickyNotesWidgetView>() 
                       ?? new StickyNotesWidgetView();
            view.DataContext = vm;
            window.Content = view;

            var layout = _storageService.GetLayout(widgetId);
            if (layout == null)
            {
                window.Left = 440;
                window.Top = 60;
            }
        }
        else if (widgetId == "omniwidget.productivity.appdock")
        {
            window = new BaseWidgetWindow(
                widgetId: "omniwidget.productivity.appdock",
                sizeCategory: WidgetSize.Large,
                windowService: _windowService,
                snappingEngine: _snappingEngine,
                storageService: _storageService,
                shortcutService: _shortcutService,
                themeManager: _themeManager
            );

            var vm = _services.GetService<AppDockWidgetViewModel>() 
                     ?? new AppDockWidgetViewModel(_gamingModeService);
            var view = _services.GetService<AppDockWidgetView>() 
                       ?? new AppDockWidgetView();
            view.DataContext = vm;
            window.Content = view;

            var layout = _storageService.GetLayout(widgetId);
            if (layout == null)
            {
                window.Left = 440;
                window.Top = 250;
            }
        }
        else if (widgetId == "omniwidget.pcmaster.controlcenter" || widgetId == "omniwidget.pcmaster.audiohub")
        {
            window = new BaseWidgetWindow(
                widgetId: widgetId,
                sizeCategory: WidgetSize.Large,
                windowService: _windowService,
                snappingEngine: _snappingEngine,
                storageService: _storageService,
                shortcutService: _shortcutService,
                themeManager: _themeManager
            );

            var vm = _services.GetService<ControlCenterWidgetViewModel>() 
                     ?? new ControlCenterWidgetViewModel(_gamingModeService);
            var view = _services.GetService<ControlCenterWidgetView>() 
                       ?? new ControlCenterWidgetView();
            view.DataContext = vm;
            window.Content = view;

            var layout = _storageService.GetLayout(widgetId);
            if (layout == null)
            {
                window.Left = 810;
                window.Top = 60;
            }
        }
        else if (widgetId == "omniwidget.pcmaster.music")
        {
            window = new BaseWidgetWindow(
                widgetId: "omniwidget.pcmaster.music",
                sizeCategory: WidgetSize.Large,
                windowService: _windowService,
                snappingEngine: _snappingEngine,
                storageService: _storageService,
                shortcutService: _shortcutService,
                themeManager: _themeManager
            );

            var vm = _services.GetService<MusicCoverflowWidgetViewModel>() 
                     ?? new MusicCoverflowWidgetViewModel(_gamingModeService);
            var view = _services.GetService<MusicCoverflowWidgetView>() 
                       ?? new MusicCoverflowWidgetView();
            view.DataContext = vm;
            window.Content = view;

            var layout = _storageService.GetLayout(widgetId);
            if (layout == null)
            {
                window.Left = 810;
                window.Top = 250;
            }
        }

        if (window != null)
        {
            // Cung cấp danh sách vị trí các widget khác để tự động hút vào mép nhau (Smart Snapping)
            window.SetOtherWidgetsProvider(() => GetOtherWidgetPositions(widgetId));

            window.Closed += (_, _) =>
            {
                _openWindows.Remove(widgetId);

                // Direct window user close saves IsVisible=false unless HideWidget already did so; do not create duplicate events
                if (!_closingWidgetIds.Remove(widgetId))
                {
                    SaveWidgetVisibilityFromSnapshot(widgetId, isVisible: false, snapshot: null);
                    StateChanged?.Invoke(this, EventArgs.Empty);
                }

                // Nếu vẫn còn widget khác mở, đảm bảo hotkey Ctrl + Alt + W được chuyển giao sang widget còn lại
                var remaining = _openWindows.Values.FirstOrDefault();
                if (remaining != null)
                {
                    var helper = new System.Windows.Interop.WindowInteropHelper(remaining);
                    if (helper.Handle != IntPtr.Zero)
                    {
                        _shortcutService.RegisterShortcuts(helper.Handle);
                    }
                }
            };

            window.GhostModeChanged += (_, _) => StateChanged?.Invoke(this, EventArgs.Empty);

            _openWindows[widgetId] = window;
            window.Show();

            if (isSupported && _profiler != null && stopwatch != null)
            {
                try
                {
                    stopwatch.Stop();
                    var afterSnapshot = _profiler.CaptureSnapshot();
                    _profiler.Record(widgetId, "Open", stopwatch.Elapsed, beforeSnapshot, afterSnapshot);
                }
                catch
                {
                    // Swallow profiler failure
                }
            }

            SaveWidgetVisibility(widgetId, isVisible: true, window);

            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void HideWidget(string widgetId)
    {
        if (_openWindows.TryGetValue(widgetId, out var win))
        {
            bool isSupported = SupportedWidgetIds.Contains(widgetId);
            WidgetPerformanceSnapshot beforeSnapshot = default;
            Stopwatch? stopwatch = null;

            if (isSupported && _profiler != null)
            {
                try
                {
                    beforeSnapshot = _profiler.CaptureSnapshot();
                    stopwatch = Stopwatch.StartNew();
                }
                catch
                {
                    // Swallow profiler failure
                }
            }

            // 1. Capture snapshot before window close while properties and HWND are valid
            var snapshot = CaptureWindowSnapshot(win);

            _closingWidgetIds.Add(widgetId);
            _openWindows.Remove(widgetId);
            try
            {
                win.Close();
            }
            finally
            {
                _closingWidgetIds.Remove(widgetId);
            }

            // 2. Persist IsVisible=false AFTER win.Close() so no internal window close callbacks can overwrite it
            SaveWidgetVisibilityFromSnapshot(widgetId, isVisible: false, snapshot);

            if (isSupported && _profiler != null && stopwatch != null)
            {
                try
                {
                    stopwatch.Stop();
                    var afterSnapshot = _profiler.CaptureSnapshot();
                    _profiler.Record(widgetId, "Close", stopwatch.Elapsed, beforeSnapshot, afterSnapshot);
                }
                catch
                {
                    // Swallow profiler failure
                }
            }

            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void ToggleGhostMode(string widgetId)
    {
        if (_openWindows.TryGetValue(widgetId, out var win))
        {
            win.ToggleGhostMode();
        }
    }

    /// <summary>
    /// Bật/Tắt Ghost Mode cho TOÀN BỘ widgets đang mở kèm hiệu ứng nháy viền nhẹ
    /// </summary>
    public void ToggleAllGhostMode()
    {
        if (_openWindows.Count == 0) return;

        bool anyNonGhost = _openWindows.Values.Any(w => !w.IsGhostMode);
        bool targetGhost = anyNonGhost;

        foreach (var window in _openWindows.Values)
        {
            window.SetGhostMode(targetGhost, triggerPulse: true);
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetWidgetPosition(string widgetId, double left, double top)
    {
        var existing = _storageService.GetLayout(widgetId);
        _storageService.SaveLayout(new WidgetLayoutConfig(
            WidgetId: widgetId,
            LeftDip: left,
            TopDip: top,
            WidthDip: existing?.WidthDip ?? 172,
            HeightDip: existing?.HeightDip ?? 80,
            MonitorDeviceName: existing?.MonitorDeviceName ?? @"\\.\DISPLAY1",
            IsGhostMode: existing?.IsGhostMode ?? false,
            IsVisible: true
        ));

        if (_openWindows.TryGetValue(widgetId, out var win))
        {
            win.SetPosition(left, top);
        }
    }

    public bool AreAnyWidgetsOpen() => _openWindows.Count > 0;

    public IReadOnlyCollection<string> GetOpenWidgetIds() => _openWindows.Keys.ToList();

    public void HideAllWidgets()
    {
        if (_openWindows.Count > 0)
        {
            _lastOpenWidgetIds.Clear();
            _lastOpenWidgetIds.AddRange(_openWindows.Keys);
        }

        var openIds = _openWindows.Keys.ToList();
        foreach (var id in openIds)
        {
            HideWidget(id);
        }
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ShowAllWidgets()
    {
        ShowWidget("omniwidget.base.clock");
        ShowWidget("omniwidget.studylocal.lunarcalendar");
        ShowWidget("omniwidget.studylocal.deadline");
        ShowWidget("omniwidget.studylocal.schedule");
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ToggleAllWidgets()
    {
        if (_openWindows.Count > 0)
        {
            HideAllWidgets();
        }
        else
        {
            if (_lastOpenWidgetIds.Count > 0)
            {
                foreach (var id in _lastOpenWidgetIds)
                {
                    ShowWidget(id);
                }
            }
            else
            {
                ShowAllWidgets();
            }
        }
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Lấy danh sách tọa độ DIPs của tất cả các widget khác đang mở
    /// </summary>
    public IEnumerable<WidgetPosition> GetOtherWidgetPositions(string currentWidgetId)
    {
        foreach (var kvp in _openWindows)
        {
            if (kvp.Key != currentWidgetId)
            {
                var w = kvp.Value;
                yield return new WidgetPosition(w.Left, w.Top, w.Width, w.Height);
            }
        }
    }

    public void RestoreVisibleWidgetsOnStartup()
    {
        IReadOnlyDictionary<string, WidgetLayoutConfig> allLayouts;
        try
        {
            allLayouts = _storageService.GetAllLayouts();
        }
        catch
        {
            return;
        }

        var visibleToRestore = WidgetRestorePlanner.PlanRestore(allLayouts);

        if (visibleToRestore.Count == 0)
        {
            // Khởi động lần đầu: Tự động hiển thị bộ widget mặc định đặc trưng Lumen để người dùng thấy ngay
            visibleToRestore = new List<string>
            {
                "omniwidget.base.clock",
                "omniwidget.productivity.appdock",
                "omniwidget.pcmaster.controlcenter"
            };
        }

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher == null) return;

        int currentIndex = 0;
        void QueueNext()
        {
            if (currentIndex >= visibleToRestore.Count) return;

            string targetWidgetId = visibleToRestore[currentIndex++];

            dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
            {
                if (!IsWidgetOpen(targetWidgetId))
                {
                    ShowWidget(targetWidgetId);
                }

                QueueNext();
            }));
        }

        QueueNext();
    }

    private WidgetRestorePlanner.WidgetStateSnapshot? CaptureWindowSnapshot(BaseWidgetWindow? window)
    {
        if (window == null) return null;

        try
        {
            double left = window.Left;
            double top = window.Top;
            double width = window.Width;
            double height = window.Height;
            bool isGhost = window.IsGhostMode;
            string monitor = @"\\.\DISPLAY1";

            var helper = new System.Windows.Interop.WindowInteropHelper(window);
            if (helper.Handle != IntPtr.Zero)
            {
                var winMonitor = _windowService.GetMonitorDeviceName(helper.Handle);
                if (!string.IsNullOrEmpty(winMonitor))
                {
                    monitor = winMonitor;
                }
            }

            return new WidgetRestorePlanner.WidgetStateSnapshot(
                LeftDip: left,
                TopDip: top,
                WidthDip: width,
                HeightDip: height,
                MonitorDeviceName: monitor,
                IsGhostMode: isGhost
            );
        }
        catch
        {
            return null;
        }
    }

    private void SaveWidgetVisibilityFromSnapshot(string widgetId, bool isVisible, WidgetRestorePlanner.WidgetStateSnapshot? snapshot)
    {
        try
        {
            var existing = _storageService.GetLayout(widgetId);
            if (isVisible)
            {
                var config = WidgetRestorePlanner.CreateVisibleConfig(
                    existing,
                    widgetId,
                    actualLeft: snapshot?.LeftDip ?? existing?.LeftDip ?? 60,
                    actualTop: snapshot?.TopDip ?? existing?.TopDip ?? 60,
                    actualWidth: snapshot?.WidthDip ?? existing?.WidthDip ?? 172,
                    actualHeight: snapshot?.HeightDip ?? existing?.HeightDip ?? 80,
                    monitorDevice: snapshot?.MonitorDeviceName ?? existing?.MonitorDeviceName,
                    isGhostMode: snapshot?.IsGhostMode ?? existing?.IsGhostMode
                );
                _storageService.SaveLayout(config);
            }
            else
            {
                var config = WidgetRestorePlanner.CreateHiddenConfigFromSnapshot(existing, widgetId, snapshot);
                _storageService.SaveLayout(config);
            }
        }
        catch
        {
            // Swallow storage failure safely
        }
    }

    private void SaveWidgetVisibility(string widgetId, bool isVisible, BaseWidgetWindow? window)
    {
        var snapshot = CaptureWindowSnapshot(window);
        SaveWidgetVisibilityFromSnapshot(widgetId, isVisible, snapshot);
    }
}
