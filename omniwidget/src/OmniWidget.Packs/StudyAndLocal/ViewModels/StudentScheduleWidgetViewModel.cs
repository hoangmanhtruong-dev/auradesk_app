using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.Packs.StudyAndLocal.Models;
using OmniWidget.Packs.StudyAndLocal.Services;
using OmniWidget.UI.ViewModels;

namespace OmniWidget.Packs.StudyAndLocal.ViewModels;

public partial class StudentScheduleWidgetViewModel : WidgetViewModelBase
{
    private readonly IScheduleStorageService _storageService;
    private List<ScheduleClassItem> _allClasses = new();

    [ObservableProperty]
    private DayOfWeek _selectedDay;

    [ObservableProperty]
    private string _selectedDayTitle = "Hôm nay";

    [ObservableProperty]
    private string _selectedDaySubtitle = "";

    [ObservableProperty]
    private ObservableCollection<ScheduleClassItem> _dayClasses = new();

    [ObservableProperty]
    private bool _hasClasses;

    [ObservableProperty]
    private bool _hasNoClasses;

    [ObservableProperty]
    private string _emptyStateMessage = "Hôm nay không có tiết học ☕";

    [ObservableProperty]
    private string _highlightBannerText = "";

    [ObservableProperty]
    private bool _hasHighlightBanner;

    [ObservableProperty]
    private string _highlightBannerColor = "#00E5FF";

    private PeriodicTimer? _timer;
    private CancellationTokenSource? _cts;

    public StudentScheduleWidgetViewModel(
        IGamingModeService gamingModeService,
        IScheduleStorageService? storageService = null) 
        : base(gamingModeService)
    {
        _storageService = storageService ?? new ScheduleStorageService();
        _selectedDay = DateTime.Today.DayOfWeek;

        _storageService.DataChanged += OnStorageDataChanged;

        LoadData();
        RefreshView();
        StartTimer();
    }

    private void OnStorageDataChanged(object? sender, EventArgs e)
    {
        TriggerRealtimeReload();
    }

    public void TriggerRealtimeReload()
    {
        void Refresh()
        {
            LoadData();
            RefreshView();
        }

        if (System.Windows.Application.Current?.Dispatcher is { } dispatcher && !dispatcher.CheckAccess())
        {
            dispatcher.Invoke(Refresh);
        }
        else
        {
            Refresh();
        }
    }

    public void LoadData()
    {
        _allClasses = _storageService.LoadSchedule();
    }

    [RelayCommand]
    public void PreviousDay()
    {
        int prev = ((int)SelectedDay - 1 + 7) % 7;
        SelectedDay = (DayOfWeek)prev;
        RefreshView();
    }

    [RelayCommand]
    public void NextDay()
    {
        int next = ((int)SelectedDay + 1) % 7;
        SelectedDay = (DayOfWeek)next;
        RefreshView();
    }

    [RelayCommand]
    public void ResetToToday()
    {
        SelectedDay = DateTime.Today.DayOfWeek;
        RefreshView();
    }

    public void RefreshView()
    {
        var viCulture = CultureInfo.GetCultureInfo("vi-VN");
        bool isToday = SelectedDay == DateTime.Today.DayOfWeek;

        string dayName = viCulture.DateTimeFormat.GetDayName(SelectedDay);
        dayName = char.ToUpper(dayName[0]) + dayName.Substring(1);

        SelectedDayTitle = isToday ? $"Hôm Nay • {dayName}" : dayName;

        // Lấy danh sách các môn học của ngày được chọn và sắp xếp theo StartTime
        var classes = _allClasses
            .Where(c => c.DayOfWeek == SelectedDay)
            .OrderBy(c => c.StartTime)
            .ToList();

        // Đánh giá ca học đang diễn ra / sắp tới
        var now = DateTime.Now;
        var nowTime = now.TimeOfDay;
        ScheduleClassItem? activeClass = null;
        ScheduleClassItem? nextClass = null;

        if (isToday)
        {
            foreach (var item in classes)
            {
                if (TimeSpan.TryParse(item.StartTime, out var start) && TimeSpan.TryParse(item.EndTime, out var end))
                {
                    if (nowTime >= start && nowTime <= end)
                    {
                        item.IsOngoing = true;
                        item.IsNextUpcoming = false;
                        int minsLeft = Math.Max(1, (int)(end - nowTime).TotalMinutes);
                        item.StatusBadge = $"Đang học (còn {minsLeft}p)";
                        activeClass = item;
                    }
                    else if (nowTime < start)
                    {
                        if (nextClass == null)
                        {
                            item.IsOngoing = false;
                            item.IsNextUpcoming = true;
                            int minsToStart = (int)(start - nowTime).TotalMinutes;
                            item.StatusBadge = minsToStart <= 60 
                                ? $"Vào lớp sau {minsToStart}p" 
                                : $"Bắt đầu lúc {item.StartTime}";
                            nextClass = item;
                        }
                        else
                        {
                            item.IsOngoing = false;
                            item.IsNextUpcoming = false;
                            item.StatusBadge = "";
                        }
                    }
                    else
                    {
                        item.IsOngoing = false;
                        item.IsNextUpcoming = false;
                        item.StatusBadge = "Đã kết thúc";
                    }
                }
            }
        }
        else
        {
            foreach (var item in classes)
            {
                item.IsOngoing = false;
                item.IsNextUpcoming = false;
                item.StatusBadge = "";
            }
        }

        DayClasses = new ObservableCollection<ScheduleClassItem>(classes);
        HasClasses = DayClasses.Count > 0;
        HasNoClasses = !HasClasses;
        SelectedDaySubtitle = $"{DayClasses.Count} ca học";
        EmptyStateMessage = isToday ? "Hôm nay không có tiết học ☕" : $"{dayName} không có tiết học ☕";

        // Thiết lập Banner thông báo trạng thái
        if (isToday)
        {
            if (activeClass != null)
            {
                HighlightBannerText = $"🔔 Đang học: {activeClass.SubjectName} ({activeClass.Room}) • {activeClass.StatusBadge}";
                HasHighlightBanner = true;
                HighlightBannerColor = "#00E5FF";
            }
            else if (nextClass != null)
            {
                HighlightBannerText = $"⏳ {nextClass.StatusBadge}: {nextClass.SubjectName} ({nextClass.Room})";
                HasHighlightBanner = true;
                HighlightBannerColor = "#FFB300";
            }
            else if (classes.Count > 0)
            {
                HighlightBannerText = "🎉 Đã hoàn thành mọi ca học hôm nay!";
                HasHighlightBanner = true;
                HighlightBannerColor = "#00E676";
            }
            else
            {
                HighlightBannerText = "";
                HasHighlightBanner = false;
            }
        }
        else
        {
            HighlightBannerText = "";
            HasHighlightBanner = false;
        }
    }

    private void StartTimer()
    {
        if (IsFrozen) return;

        _cts = new CancellationTokenSource();
        // Cập nhật mỗi 30 giây để đếm ngược vào lớp chính xác
        _timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        _ = RunLoopAsync(_timer, _cts.Token);
    }

    private void StopTimer()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        _timer?.Dispose();
        _timer = null;
    }

    private async Task RunLoopAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                if (System.Windows.Application.Current?.Dispatcher is { } dispatcher && !dispatcher.CheckAccess())
                {
                    dispatcher.Invoke(RefreshView);
                }
                else
                {
                    RefreshView();
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    protected override void OnFrozen()
    {
        // 0% CPU khi Fullscreen
        StopTimer();
    }

    protected override void OnUnfrozen()
    {
        RefreshView();
        StartTimer();
    }

    public override void Dispose()
    {
        StopTimer();
        _storageService.DataChanged -= OnStorageDataChanged;
        base.Dispose();
    }
}
