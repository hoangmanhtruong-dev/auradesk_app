using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OmniWidget.App.Services;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.Packs.Base;
using OmniWidget.Packs.CozyAesthetic;
using OmniWidget.Packs.Finance;
using OmniWidget.Packs.PCMaster;
using OmniWidget.Packs.Productivity;
using OmniWidget.Packs.StudyAndLocal;
using OmniWidget.Packs.StudyAndLocal.Models;
using OmniWidget.Packs.StudyAndLocal.Services;
using OmniWidget.Store.Catalog;
using OmniWidget.Store.Licensing;
using OmniWidget.Store.Trial;
using OmniWidget.UI.Themes;

namespace OmniWidget.App.ViewModels;

public enum DashboardTab
{
    ExplorePacks,
    ActiveWidgets,
    DataEditor,
    Makeover,
    Settings
}

public record PackDisplayItem(
    string PackId,
    string Title,
    string Description,
    string BadgeText,
    string BadgeColor,
    bool IsUnlocked,
    bool CanTrial,
    IReadOnlyList<WidgetDisplayItem> Widgets
);

public partial class WidgetDisplayItem : ObservableObject
{
    public string WidgetId { get; init; } = "";
    public string Name { get; init; } = "";
    public string SizeText { get; init; } = "";
    public string Description { get; init; } = "";
    public bool IsAvailable { get; init; }

    [ObservableProperty]
    private bool _isOpen;

    public WidgetDisplayItem(string widgetId, string name, string sizeText, string description, bool isAvailable, bool isOpen = false)
    {
        WidgetId = widgetId;
        Name = name;
        SizeText = sizeText;
        Description = description;
        IsAvailable = isAvailable;
        _isOpen = isOpen;
    }
}

public partial class DashboardViewModel : ObservableObject, IDisposable
{
    private readonly IWidgetWindowManager _windowManager;
    private readonly IGamingModeService _gamingModeService;
    private readonly IStoreLicenseService _licenseService;
    private readonly ITrialManager _trialManager;
    private readonly IThemeManager _themeManager;
    private readonly IDeadlineStorageService _deadlineStorage;
    private readonly IScheduleStorageService _scheduleStorage;
    private readonly IDesktopMakeoverService _makeoverService;
    private readonly IStartupService _startupService;

    // Detachable named event handlers to prevent lifetime leaks
    private readonly EventHandler<GamingModeEventArgs> _gamingModeStateChangedHandler;
    private readonly EventHandler _windowManagerStateChangedHandler;
    private readonly EventHandler _themeChangedHandler;

    // Navigation
    [ObservableProperty]
    private DashboardTab _currentTab = DashboardTab.ExplorePacks;

    [ObservableProperty]
    private string _appTitle = "OmniWidget Dashboard";

    // Gaming Mode & Global Status
    [ObservableProperty]
    private bool _isGamingModeActive;

    [ObservableProperty]
    private string _gamingModeStatusText = "Zero-Impact Gaming Mode: Sẵn sàng (0% CPU khi Fullscreen)";

    // Theme Management
    [ObservableProperty]
    private ThemeType _currentTheme = ThemeType.FluentModern;

    // Widget Active States
    [ObservableProperty]
    private bool _isClockOpen;

    [ObservableProperty]
    private bool _isClockGhostMode;

    [ObservableProperty]
    private bool _isLunarOpen;

    [ObservableProperty]
    private bool _isLunarGhostMode;

    [ObservableProperty]
    private bool _isDeadlineOpen;

    [ObservableProperty]
    private bool _isDeadlineGhostMode;

    [ObservableProperty]
    private bool _isScheduleOpen;

    [ObservableProperty]
    private bool _isScheduleGhostMode;

    [ObservableProperty]
    private int _activeWidgetsCount;

    [ObservableProperty]
    private bool _hasAnyGhostMode;

    // Pack Catalog
    [ObservableProperty]
    private ObservableCollection<PackDisplayItem> _packs = new();

    // 1-Click Makeover Presets
    [ObservableProperty]
    private ObservableCollection<DesktopPreset> _makeoverPresets = new();

    [ObservableProperty]
    private string _makeoverStatusMessage = "";

    [ObservableProperty]
    private bool _hasMakeoverStatus;

    // Settings
    [ObservableProperty]
    private bool _isStartupEnabled;

    // ==========================================
    // Visual Data Editor: Deadline Section
    // ==========================================
    [ObservableProperty]
    private ObservableCollection<DeadlineItem> _deadlines = new();

    [ObservableProperty]
    private DeadlineItem? _selectedDeadline;

    [ObservableProperty]
    private string _deadlineTitle = "";

    [ObservableProperty]
    private string _deadlineSubject = "";

    [ObservableProperty]
    private DateTime? _deadlineDueDate = DateTime.Today.AddDays(3);

    [ObservableProperty]
    private int _deadlineDueHour = 23;

    [ObservableProperty]
    private int _deadlineDueMinute = 59;

    [ObservableProperty]
    private bool _isEditingDeadline;

    [ObservableProperty]
    private string _deadlineSyncStatus = "";

    [ObservableProperty]
    private bool _hasDeadlineSyncStatus;

    public ObservableCollection<int> AvailableHours { get; } = new(Enumerable.Range(0, 24));
    public ObservableCollection<int> AvailableMinutes { get; } = new(new[] { 0, 5, 10, 15, 20, 25, 30, 35, 40, 45, 50, 55, 59 });

    // ==========================================
    // Visual Data Editor: Schedule Section
    // ==========================================
    private List<ScheduleClassItem> _allScheduleClasses = new();

    [ObservableProperty]
    private DayOfWeek _selectedScheduleDay = DayOfWeek.Monday;

    [ObservableProperty]
    private string _selectedScheduleDayName = "Thứ 2 (Monday)";

    [ObservableProperty]
    private ObservableCollection<ScheduleClassItem> _dayClasses = new();

    [ObservableProperty]
    private ScheduleClassItem? _selectedClass;

    [ObservableProperty]
    private string _classSubjectName = "";

    [ObservableProperty]
    private string _classRoom = "";

    [ObservableProperty]
    private string _classLecturer = "";

    [ObservableProperty]
    private string _classStartTime = "07:30";

    [ObservableProperty]
    private string _classEndTime = "09:30";

    [ObservableProperty]
    private string _classNote = "";

    [ObservableProperty]
    private bool _isEditingClass;

    [ObservableProperty]
    private string _scheduleSyncStatus = "";

    [ObservableProperty]
    private bool _hasScheduleSyncStatus;

    public DashboardViewModel(
        IWidgetWindowManager windowManager,
        IGamingModeService gamingModeService,
        IStoreLicenseService licenseService,
        ITrialManager trialManager,
        IThemeManager themeManager,
        IDeadlineStorageService deadlineStorage,
        IScheduleStorageService scheduleStorage,
        IDesktopMakeoverService makeoverService,
        IStartupService startupService)
    {
        _windowManager = windowManager;
        _gamingModeService = gamingModeService;
        _licenseService = licenseService;
        _trialManager = trialManager;
        _themeManager = themeManager;
        _deadlineStorage = deadlineStorage;
        _scheduleStorage = scheduleStorage;
        _makeoverService = makeoverService;
        _startupService = startupService;

        _gamingModeStateChangedHandler = OnGamingModeStateChanged;
        _windowManagerStateChangedHandler = OnWindowManagerStateChanged;
        _themeChangedHandler = OnThemeChanged;

        _currentTheme = _themeManager.CurrentTheme;
        _isStartupEnabled = _startupService.IsRunAtStartupEnabled();

        _gamingModeService.StateChanged += _gamingModeStateChangedHandler;
        _windowManager.StateChanged += _windowManagerStateChangedHandler;
        _themeManager.ThemeChanged += _themeChangedHandler;

        InitializeCatalog();
        InitializeMakeoverPresets();
        LoadDeadlineData();
        LoadScheduleData();
        UpdateWidgetStates();
    }

    private bool _isDisposed;

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        _gamingModeService.StateChanged -= _gamingModeStateChangedHandler;
        _windowManager.StateChanged -= _windowManagerStateChangedHandler;
        _themeManager.ThemeChanged -= _themeChangedHandler;

        Packs.Clear();
        Deadlines.Clear();
        DayClasses.Clear();
        _allScheduleClasses.Clear();
        MakeoverPresets.Clear();

        GC.SuppressFinalize(this);
    }

    private void OnGamingModeStateChanged(object? sender, GamingModeEventArgs e)
    {
        IsGamingModeActive = e.IsFullscreenAppActive;
        GamingModeStatusText = e.IsFullscreenAppActive 
            ? "Zero-Impact Gaming Mode: ĐANG HOẠT ĐỘNG (0.0% CPU/GPU)" 
            : "Zero-Impact Gaming Mode: Sẵn sàng (0% CPU khi Fullscreen)";
    }

    private void OnWindowManagerStateChanged(object? sender, EventArgs e)
    {
        UpdateWidgetStates();
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        CurrentTheme = _themeManager.CurrentTheme;
    }

    private void UpdateWidgetStates()
    {
        IsClockOpen = _windowManager.IsWidgetOpen("omniwidget.base.clock");
        IsClockGhostMode = _windowManager.IsGhostMode("omniwidget.base.clock");

        IsLunarOpen = _windowManager.IsWidgetOpen("omniwidget.studylocal.lunarcalendar");
        IsLunarGhostMode = _windowManager.IsGhostMode("omniwidget.studylocal.lunarcalendar");

        IsDeadlineOpen = _windowManager.IsWidgetOpen("omniwidget.studylocal.deadline");
        IsDeadlineGhostMode = _windowManager.IsGhostMode("omniwidget.studylocal.deadline");

        IsScheduleOpen = _windowManager.IsWidgetOpen("omniwidget.studylocal.schedule");
        IsScheduleGhostMode = _windowManager.IsGhostMode("omniwidget.studylocal.schedule");

        int count = _windowManager.GetOpenWidgetIds().Count;
        ActiveWidgetsCount = count;

        HasAnyGhostMode = _windowManager.GetOpenWidgetIds().Any(id => _windowManager.IsGhostMode(id));

        if (Packs != null)
        {
            foreach (var pack in Packs)
            {
                foreach (var w in pack.Widgets)
                {
                    w.IsOpen = _windowManager.IsWidgetOpen(w.WidgetId);
                }
            }
        }
    }

    private void InitializeCatalog()
    {
        Packs = new ObservableCollection<PackDisplayItem>
        {
            new(
                PackId: StoreAddOnIds.BasePack,
                Title: "Gói Cơ Bản (Base Pack)",
                Description: "Bộ tiện ích thiết yếu tặng kèm miễn phí cho mọi máy tính Windows 11.",
                BadgeText: "Miễn Phí • Đã mở khóa",
                BadgeColor: "#00E676",
                IsUnlocked: true,
                CanTrial: false,
                Widgets: new List<WidgetDisplayItem>
                {
                    new(new DigitalClockDefinition().Id, "Đồng Hồ Số Fluent", "172 x 80 DIPs", "Đồng hồ hiển thị giờ, phút, giây và thứ ngày tháng", true),
                    new(new StandByClockXLDefinition().Id, "Đồng Hồ StandBy XL", "356 x 172 DIPs", "Đồng hồ StandBy cỡ lớn với số điện tử tabular khổng lồ, kim giây kỹ thuật và lịch ngày chuẩn tiếng Việt", true),
                    new(new StandByCalendarDefinition().Id, "Lịch Tháng StandBy", "356 x 172 DIPs", "Lịch tháng StandBy phong cách iOS với ngày nổi bật, ma trận 42 ô ngày và điều hướng tháng mượt mà", true),
                    new(new WorldClockTrioDefinition().Id, "Đồng Hồ Thế Giới Trio", "356 x 172 DIPs", "Bộ ba đồng hồ thế giới Hà Nội, Tokyo và New York với mặt số analog tối giản và giờ điện tử đồng bộ", true),
                    new(new SystemMonitorStandByDefinition().Id, "System Monitor StandBy", "356 x 172 DIPs", "Giám sát hiệu năng CPU, RAM và ứng dụng theo thời gian thực phong cách phần cứng StandBy, tự động đưa về 0% CPU khi chơi game", true),
                    new(new WeatherMiniDefinition().Id, "Thời Tiết Mini", "172 x 80 DIPs", "Nhiệt độ và biểu tượng thời tiết địa phương", false),
                    new(new QuickNotesDefinition().Id, "Ghi Chú Nhanh", "172 x 172 DIPs", "Ghi chú dán trực tiếp trên Desktop với bảng màu Pastel Bento", true)
                }
            ),
            new(
                PackId: StoreAddOnIds.StudyAndLocalPack,
                Title: "Study & Local Pack (Học Tập & Bản Địa)",
                Description: "Gói tiện ích thiết yếu cho học sinh, sinh viên và người dùng Việt Nam.",
                BadgeText: "Study & Local • Đã mở khóa",
                BadgeColor: "#00E5FF",
                IsUnlocked: true,
                CanTrial: false,
                Widgets: new List<WidgetDisplayItem>
                {
                    new(new LunarCalendarDefinition().Id, "Lịch Âm Việt Nam", "172 x 172 DIPs", "Lịch vạn niên, Can Chi, 24 Tiết khí, Rằm & Mùng 1", true),
                    new(new DeadlineCountdownDefinition().Id, "Đếm Ngược Deadline", "172 x 80 DIPs", "Đồng hồ đếm ngược từng giây đến hạn nộp bài, thi cử", true),
                    new(new StudentScheduleDefinition().Id, "Thời Khóa Biểu Sinh Viên", "356 x 172 DIPs", "Thời khóa biểu theo thứ, tự nhận diện ca học", true)
                }
            ),
            new(
                PackId: StoreAddOnIds.ProductivityPack,
                Title: "Productivity Pack (Năng Suất Cao)",
                Description: "Tối ưu hóa thời gian và công việc theo phương pháp Pomodoro.",
                BadgeText: "Xem Trước",
                BadgeColor: "#FFA000",
                IsUnlocked: false,
                CanTrial: true,
                Widgets: new List<WidgetDisplayItem>
                {
                    new(new AppDockDefinition().Id, "App Dock Launcher", "356 x 172 DIPs", "Thanh dock khởi chạy ứng dụng nhanh phong cách Squircle Bento", true),
                    new(new PomodoroDefinition().Id, "Pomodoro Timer", "172 x 80 DIPs", "Đồng hồ bấm giờ làm việc 25/5", false),
                    new(new SmartToDoDefinition().Id, "Smart To-Do", "172 x 172 DIPs", "Danh sách nhiệm vụ thông minh", false),
                    new(new MiniCalendarDefinition().Id, "Mini Calendar", "172 x 172 DIPs", "Lịch tháng gọn gàng", false)
                }
            ),
            new(
                PackId: StoreAddOnIds.PCMasterPack,
                Title: "PC Master Pack (Theo Dõi Phần Cứng)",
                Description: "Giám sát hiệu năng CPU, GPU, RAM và điều khiển âm thanh.",
                BadgeText: "Xem Trước",
                BadgeColor: "#AB47BC",
                IsUnlocked: false,
                CanTrial: true,
                Widgets: new List<WidgetDisplayItem>
                {
                    new(new ControlCenterDefinition().Id, "Trung Tâm Điều Khiển Bento", "356 x 172 DIPs", "Điều khiển thiết bị âm thanh CoreAudio, âm lượng Coral, độ sáng Sun và HDR", true),
                    new(new MusicCoverflowDefinition().Id, "Music Player 3D Coverflow", "356 x 172 DIPs", "Trình phát nhạc với hiệu ứng album 3D Coverflow nghiêng góc và đĩa than xoay", true),
                    new(new SystemMonitorDefinition().Id, "System Monitor", "356 x 80 DIPs", "Theo dõi xung nhịp CPU, RAM, GPU real-time", false),
                    new(new AudioMediaHubDefinition().Id, "Audio & Media Hub", "172 x 80 DIPs", "Trình điều khiển media và âm lượng", false)
                }
            ),
            new(
                PackId: StoreAddOnIds.AestheticPack,
                Title: "Cozy Aesthetic Pack (Trang Trí)",
                Description: "Tạo không gian ấm áp, thư giãn ngay trên màn hình nền.",
                BadgeText: "Xem Trước",
                BadgeColor: "#FF7043",
                IsUnlocked: false,
                CanTrial: true,
                Widgets: new List<WidgetDisplayItem>
                {
                    new(new RetroFlipClockDefinition().Id, "Retro Flip Clock", "172 x 80 DIPs", "Đồng hồ lật cổ điển vintage", false),
                    new(new PolaroidPhotoDefinition().Id, "Polaroid Photo Frame", "172 x 172 DIPs", "Khung ảnh kỉ niệm đổi ngẫu nhiên", false),
                    new(new DesktopBonsaiDefinition().Id, "Desktop Bonsai", "80 x 80 DIPs", "Cây xanh ảo lớn lên từng ngày", false)
                }
            ),
            new(
                PackId: StoreAddOnIds.FinancePack,
                Title: "Finance Pack (Tài Chính & Thị Trường)",
                Description: "Cập nhật biến động tỷ giá, thị trường chứng khoán và crypto.",
                BadgeText: "Xem Trước",
                BadgeColor: "#26A69A",
                IsUnlocked: false,
                CanTrial: true,
                Widgets: new List<WidgetDisplayItem>
                {
                    new(new LiveMarketTickerDefinition().Id, "Live Market Ticker", "356 x 80 DIPs", "Biến động VN-Index, S&P500, BTC", false),
                    new(new CurrencyConverterDefinition().Id, "Quick Currency Converter", "172 x 80 DIPs", "Chuyển đổi USD, EUR sang VND", false)
                }
            )
        };
    }

    private void InitializeMakeoverPresets()
    {
        MakeoverPresets = new ObservableCollection<DesktopPreset>(_makeoverService.Presets);
    }

    // ==========================================
    // Navigation & Commands
    // ==========================================
    [RelayCommand]
    public void Navigate(DashboardTab tab)
    {
        CurrentTab = tab;
    }

    [RelayCommand]
    public void OpenActiveWidgetsTab()
    {
        CurrentTab = DashboardTab.ActiveWidgets;
    }

    [RelayCommand]
    public void ChangeTheme(ThemeType theme)
    {
        CurrentTheme = theme;
        _themeManager.CurrentTheme = theme;
    }

    [RelayCommand]
    public void ApplyMakeoverPreset(string presetId)
    {
        bool success = _makeoverService.ApplyPreset(presetId);
        if (success)
        {
            var p = _makeoverService.GetPreset(presetId);
            MakeoverStatusMessage = $"✦ Đã áp dụng layout '{p?.Title}' và đổi theme thành công!";
            HasMakeoverStatus = true;
            UpdateWidgetStates();
        }
    }

    [RelayCommand]
    public void ToggleStartup()
    {
        bool newState = !IsStartupEnabled;
        _startupService.SetRunAtStartup(newState);
        IsStartupEnabled = _startupService.IsRunAtStartupEnabled();
    }

    partial void OnIsStartupEnabledChanged(bool value)
    {
        if (value != _startupService.IsRunAtStartupEnabled())
        {
            _startupService.SetRunAtStartup(value);
        }
    }

    // ==========================================
    // Widget Toggle Commands
    // ==========================================
    [RelayCommand]
    public void ToggleWidget(string widgetId)
    {
        _windowManager.ToggleWidget(widgetId);
        UpdateWidgetStates();
    }

    [RelayCommand]
    public void ToggleGhost(string widgetId)
    {
        _windowManager.ToggleGhostMode(widgetId);
        UpdateWidgetStates();
    }

    [RelayCommand]
    public void ToggleAllGhostMode()
    {
        _windowManager.ToggleAllGhostMode();
        UpdateWidgetStates();
    }

    [RelayCommand]
    public void ShowAllWidgets()
    {
        _windowManager.ShowAllWidgets();
        UpdateWidgetStates();
    }

    [RelayCommand]
    public void HideAllWidgets()
    {
        _windowManager.HideAllWidgets();
        UpdateWidgetStates();
    }

    [RelayCommand]
    public async Task StartTrialAsync(string widgetId)
    {
        _trialManager.StartTrial(widgetId, "omniwidget.trial", TimeSpan.FromMinutes(15));
        await Task.CompletedTask;
    }

    [RelayCommand]
    public async Task PurchasePackAsync(string addOnId)
    {
        await _licenseService.PurchasePackAsync(addOnId);
    }

    // ==========================================
    // Deadline Editor Logic & Real-time Sync
    // ==========================================
    public void LoadDeadlineData()
    {
        var items = _deadlineStorage.LoadDeadlines();
        var sorted = items.OrderBy(d => d.DueDate).ToList();
        Deadlines = new ObservableCollection<DeadlineItem>(sorted);
        if (Deadlines.Count > 0 && SelectedDeadline == null)
        {
            SelectDeadline(Deadlines[0]);
        }
    }

    partial void OnSelectedDeadlineChanged(DeadlineItem? value)
    {
        if (value != null)
        {
            DeadlineTitle = value.Title;
            DeadlineSubject = value.Subject;
            DeadlineDueDate = value.DueDate.Date;
            DeadlineDueHour = value.DueDate.Hour;
            DeadlineDueMinute = value.DueDate.Minute;
            IsEditingDeadline = true;
        }
        else
        {
            IsEditingDeadline = false;
        }
    }

    [RelayCommand]
    public void SelectDeadline(DeadlineItem? item)
    {
        SelectedDeadline = item;
        if (item == null)
        {
            NewDeadline();
        }
    }

    [RelayCommand]
    public void NewDeadline()
    {
        SelectedDeadline = null;
        DeadlineTitle = "";
        DeadlineSubject = "";
        DeadlineDueDate = DateTime.Today.AddDays(3);
        DeadlineDueHour = 23;
        DeadlineDueMinute = 59;
        IsEditingDeadline = false;
        HasDeadlineSyncStatus = false;
    }

    [RelayCommand]
    public void SaveDeadline()
    {
        string title = string.IsNullOrWhiteSpace(DeadlineTitle) ? "Bài tập / Hạn chót mới" : DeadlineTitle.Trim();
        string subject = string.IsNullOrWhiteSpace(DeadlineSubject) ? "Chuyên ngành" : DeadlineSubject.Trim();
        var baseDate = DeadlineDueDate ?? DateTime.Today.AddDays(3);
        var finalDueDate = baseDate.Date.AddHours(DeadlineDueHour).AddMinutes(DeadlineDueMinute);

        DeadlineItem targetItem;
        if (IsEditingDeadline && SelectedDeadline != null)
        {
            SelectedDeadline.Title = title;
            SelectedDeadline.Subject = subject;
            SelectedDeadline.DueDate = finalDueDate;
            targetItem = SelectedDeadline;
        }
        else
        {
            targetItem = new DeadlineItem
            {
                Title = title,
                Subject = subject,
                DueDate = finalDueDate,
                CreatedDate = DateTime.Now
            };
            Deadlines.Add(targetItem);
        }

        // Tự động sắp xếp lại danh sách mà duy trì đúng selection
        var sorted = Deadlines.OrderBy(d => d.DueDate).ToList();
        Deadlines.Clear();
        foreach (var item in sorted)
        {
            Deadlines.Add(item);
        }
        SelectedDeadline = targetItem;
        IsEditingDeadline = true;

        // Lưu vào Storage và tự động bắn sự kiện cập nhật tức thì ra widget ngoài desktop
        _deadlineStorage.SaveDeadlines(Deadlines);

        DeadlineSyncStatus = $"✓ Đã lưu và đồng bộ tức thì ra Desktop ({DateTime.Now:HH:mm:ss})";
        HasDeadlineSyncStatus = true;
    }

    [RelayCommand]
    public void DeleteDeadline()
    {
        if (SelectedDeadline != null)
        {
            var itemToDelete = SelectedDeadline;
            Deadlines.Remove(itemToDelete);
            _deadlineStorage.SaveDeadlines(Deadlines);
            NewDeadline();

            DeadlineSyncStatus = $"✓ Đã xóa và cập nhật ra Desktop ({DateTime.Now:HH:mm:ss})";
            HasDeadlineSyncStatus = true;
        }
    }

    // ==========================================
    // Schedule Editor Logic & Real-time Sync
    // ==========================================
    public void LoadScheduleData()
    {
        _allScheduleClasses = _scheduleStorage.LoadSchedule();
        RefreshDaySchedule();
    }

    [RelayCommand]
    public void SelectScheduleDay(object? dayParam)
    {
        if (dayParam is DayOfWeek day)
        {
            SelectedScheduleDay = day;
        }
        else if (dayParam is string dayStr && Enum.TryParse<DayOfWeek>(dayStr, out var parsed))
        {
            SelectedScheduleDay = parsed;
        }

        var viCulture = CultureInfo.GetCultureInfo("vi-VN");
        string dayName = viCulture.DateTimeFormat.GetDayName(SelectedScheduleDay);
        SelectedScheduleDayName = $"{char.ToUpper(dayName[0]) + dayName.Substring(1)} ({SelectedScheduleDay})";

        RefreshDaySchedule();
    }

    private void RefreshDaySchedule(ScheduleClassItem? keepSelection = null)
    {
        var classes = _allScheduleClasses
            .Where(c => c.DayOfWeek == SelectedScheduleDay)
            .OrderBy(c => c.StartTime)
            .ToList();

        DayClasses.Clear();
        foreach (var item in classes)
        {
            DayClasses.Add(item);
        }

        if (keepSelection != null && DayClasses.Contains(keepSelection))
        {
            SelectedClass = keepSelection;
        }
        else if (DayClasses.Count > 0)
        {
            SelectedClass = DayClasses[0];
        }
        else
        {
            NewClass();
        }
    }

    partial void OnSelectedClassChanged(ScheduleClassItem? value)
    {
        if (value != null)
        {
            ClassSubjectName = value.SubjectName;
            ClassRoom = value.Room;
            ClassLecturer = value.Lecturer;
            ClassStartTime = value.StartTime;
            ClassEndTime = value.EndTime;
            ClassNote = value.Note;
            IsEditingClass = true;
        }
        else
        {
            IsEditingClass = false;
        }
    }

    [RelayCommand]
    public void SelectClass(ScheduleClassItem? item)
    {
        SelectedClass = item;
        if (item == null)
        {
            NewClass();
        }
    }

    [RelayCommand]
    public void NewClass()
    {
        SelectedClass = null;
        ClassSubjectName = "";
        ClassRoom = "";
        ClassLecturer = "";
        ClassStartTime = "07:30";
        ClassEndTime = "09:30";
        ClassNote = "";
        IsEditingClass = false;
        HasScheduleSyncStatus = false;
    }

    [RelayCommand]
    public void SaveClass()
    {
        string subject = string.IsNullOrWhiteSpace(ClassSubjectName) ? "Môn học mới" : ClassSubjectName.Trim();
        string room = string.IsNullOrWhiteSpace(ClassRoom) ? "Phòng học" : ClassRoom.Trim();
        string lecturer = ClassLecturer?.Trim() ?? "";
        string start = string.IsNullOrWhiteSpace(ClassStartTime) ? "07:30" : ClassStartTime.Trim();
        string end = string.IsNullOrWhiteSpace(ClassEndTime) ? "09:30" : ClassEndTime.Trim();
        string note = ClassNote?.Trim() ?? "";

        ScheduleClassItem targetClass;
        if (IsEditingClass && SelectedClass != null)
        {
            SelectedClass.SubjectName = subject;
            SelectedClass.Room = room;
            SelectedClass.Lecturer = lecturer;
            SelectedClass.StartTime = start;
            SelectedClass.EndTime = end;
            SelectedClass.Note = note;
            SelectedClass.DayOfWeek = SelectedScheduleDay;
            targetClass = SelectedClass;
        }
        else
        {
            targetClass = new ScheduleClassItem
            {
                DayOfWeek = SelectedScheduleDay,
                SubjectName = subject,
                Room = room,
                Lecturer = lecturer,
                StartTime = start,
                EndTime = end,
                Note = note
            };
            _allScheduleClasses.Add(targetClass);
        }

        _scheduleStorage.SaveSchedule(_allScheduleClasses);
        RefreshDaySchedule(targetClass);

        ScheduleSyncStatus = $"✓ Đã lưu và đồng bộ tức thì ra Desktop ({DateTime.Now:HH:mm:ss})";
        HasScheduleSyncStatus = true;
    }

    [RelayCommand]
    public void DeleteClass()
    {
        if (SelectedClass != null)
        {
            _allScheduleClasses.Remove(SelectedClass);
            _scheduleStorage.SaveSchedule(_allScheduleClasses);
            RefreshDaySchedule(null);

            ScheduleSyncStatus = $"✓ Đã xóa ca học và đồng bộ ra Desktop ({DateTime.Now:HH:mm:ss})";
            HasScheduleSyncStatus = true;
        }
    }
}
