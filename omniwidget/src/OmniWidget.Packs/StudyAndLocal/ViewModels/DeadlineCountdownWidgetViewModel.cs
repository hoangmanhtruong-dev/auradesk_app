using System;
using System.Collections.ObjectModel;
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

public partial class DeadlineCountdownWidgetViewModel : WidgetViewModelBase
{
    private readonly IDeadlineStorageService _storageService;

    [ObservableProperty]
    private ObservableCollection<DeadlineItem> _deadlines = new();

    [ObservableProperty]
    private int _currentIndex;

    [ObservableProperty]
    private DeadlineItem? _currentDeadline;

    [ObservableProperty]
    private string _title = "Chưa có deadline";

    [ObservableProperty]
    private string _subject = "";

    [ObservableProperty]
    private string _formattedCountdown = "00 ngày 00:00:00";

    [ObservableProperty]
    private string _urgencyText = "An toàn";

    [ObservableProperty]
    private string _urgencyColor = "#00E676";

    [ObservableProperty]
    private string _urgencyBackground = "#1F00E676";

    [ObservableProperty]
    private double _progressPercent = 0.0;

    [ObservableProperty]
    private string _dueDateFormatted = "";

    [ObservableProperty]
    private string _counterText = "1/1";

    // New item inputs
    [ObservableProperty]
    private string _newTitle = "";

    [ObservableProperty]
    private string _newSubject = "";

    [ObservableProperty]
    private int _newDaysOffset = 3;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNormalMode))]
    private bool _isAddMode;

    public bool IsNormalMode => !IsAddMode;

    private PeriodicTimer? _timer;
    private CancellationTokenSource? _cts;

    public DeadlineCountdownWidgetViewModel(
        IGamingModeService gamingModeService,
        IDeadlineStorageService? storageService = null) 
        : base(gamingModeService)
    {
        _storageService = storageService ?? new DeadlineStorageService();

        _storageService.DataChanged += OnStorageDataChanged;

        LoadData();
        UpdateCountdown();
        StartCountdownTimer();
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
            UpdateCountdown();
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
        var items = _storageService.LoadDeadlines();
        // Sắp xếp các deadline theo thứ tự thời gian hết hạn gần nhất lên trước
        var sorted = items.OrderBy(d => d.DueDate).ToList();
        Deadlines = new ObservableCollection<DeadlineItem>(sorted);
        CurrentIndex = 0;
        SelectCurrentDeadline();
    }

    public void SelectCurrentDeadline()
    {
        if (Deadlines.Count == 0)
        {
            CurrentDeadline = null;
            Title = "Chưa có deadline";
            Subject = "Bấm '+' để thêm mốc mới";
            FormattedCountdown = "-- : -- : --";
            UrgencyText = "Trống";
            UrgencyColor = "#88FFFFFF";
            UrgencyBackground = "#20FFFFFF";
            ProgressPercent = 0;
            DueDateFormatted = "";
            CounterText = "0/0";
            return;
        }

        if (CurrentIndex < 0) CurrentIndex = 0;
        if (CurrentIndex >= Deadlines.Count) CurrentIndex = Deadlines.Count - 1;

        CurrentDeadline = Deadlines[CurrentIndex];
        Title = CurrentDeadline.Title;
        Subject = string.IsNullOrWhiteSpace(CurrentDeadline.Subject) ? "Môn học / Dự án" : CurrentDeadline.Subject;
        DueDateFormatted = CurrentDeadline.DueDate.ToString("dd/MM/yyyy HH:mm");
        CounterText = $"{CurrentIndex + 1}/{Deadlines.Count}";

        UpdateCountdown();
    }

    [RelayCommand]
    public void NextDeadline()
    {
        if (Deadlines.Count <= 1) return;
        CurrentIndex = (CurrentIndex + 1) % Deadlines.Count;
        SelectCurrentDeadline();
    }

    [RelayCommand]
    public void PreviousDeadline()
    {
        if (Deadlines.Count <= 1) return;
        CurrentIndex = (CurrentIndex - 1 + Deadlines.Count) % Deadlines.Count;
        SelectCurrentDeadline();
    }

    [RelayCommand]
    public void DeleteCurrentDeadline()
    {
        if (Deadlines.Count == 0)
        {
            SelectCurrentDeadline();
            return;
        }

        if (CurrentDeadline != null)
        {
            Deadlines.Remove(CurrentDeadline);
            _storageService.SaveDeadlines(Deadlines);
        }

        if (CurrentIndex >= Deadlines.Count)
        {
            CurrentIndex = Math.Max(0, Deadlines.Count - 1);
        }
        SelectCurrentDeadline();
    }

    [RelayCommand]
    public void ToggleAddMode()
    {
        IsAddMode = !IsAddMode;
        if (IsAddMode)
        {
            NewTitle = "";
            NewSubject = "";
            NewDaysOffset = 3;
        }
    }

    [RelayCommand]
    public void CancelAddMode()
    {
        IsAddMode = false;
        NewTitle = "";
        NewSubject = "";
    }

    [RelayCommand]
    public void SetDaysOffset(object? parameter)
    {
        if (parameter is int d) NewDaysOffset = d;
        else if (parameter != null && int.TryParse(parameter.ToString(), out int parsed)) NewDaysOffset = parsed;
    }

    [RelayCommand]
    public void AddQuickDeadline()
    {
        string title = string.IsNullOrWhiteSpace(NewTitle) ? "Bài Tập / Đồ Án Mới" : NewTitle.Trim();
        string subject = string.IsNullOrWhiteSpace(NewSubject) ? "Chuyên ngành" : NewSubject.Trim();
        int days = NewDaysOffset > 0 ? NewDaysOffset : 3;

        var newItem = new DeadlineItem
        {
            Title = title,
            Subject = subject,
            DueDate = DateTime.Now.AddDays(days).Date.AddHours(23).AddMinutes(59),
            CreatedDate = DateTime.Now
        };

        Deadlines.Add(newItem);
        var sorted = Deadlines.OrderBy(d => d.DueDate).ToList();
        Deadlines = new ObservableCollection<DeadlineItem>(sorted);
        _storageService.SaveDeadlines(Deadlines);

        CurrentIndex = Deadlines.IndexOf(newItem);
        SelectCurrentDeadline();

        NewTitle = "";
        NewSubject = "";
        IsAddMode = false;
    }

    public void UpdateCountdown()
    {
        if (CurrentDeadline == null) return;

        var now = DateTime.Now;
        var remaining = CurrentDeadline.DueDate - now;

        // Tính độ khẩn cấp và màu sắc
        var urgency = DeadlineItem.GetUrgency(remaining);
        var (label, color, bg) = DeadlineItem.GetUrgencyVisuals(urgency);
        UrgencyText = label;
        UrgencyColor = color;
        UrgencyBackground = bg;

        // Định dạng thời gian đếm ngược
        if (remaining.TotalSeconds <= 0)
        {
            var overdue = now - CurrentDeadline.DueDate;
            FormattedCountdown = overdue.TotalDays >= 1
                ? $"Quá hạn {(int)overdue.TotalDays} ngày {overdue.Hours}h"
                : $"Quá hạn {overdue.Hours:D2}:{overdue.Minutes:D2}:{overdue.Seconds:D2}";
            ProgressPercent = 100.0;
        }
        else
        {
            int days = (int)remaining.TotalDays;
            if (days > 0)
            {
                FormattedCountdown = $"{days} ngày {remaining.Hours:D2}:{remaining.Minutes:D2}:{remaining.Seconds:D2}";
            }
            else
            {
                FormattedCountdown = $"{remaining.Hours:D2}:{remaining.Minutes:D2}:{remaining.Seconds:D2}";
            }

            // Thanh tiến độ: tỷ lệ thời gian đã trôi qua
            var totalTime = CurrentDeadline.DueDate - CurrentDeadline.CreatedDate;
            if (totalTime.TotalSeconds > 0)
            {
                var elapsed = now - CurrentDeadline.CreatedDate;
                double pct = (elapsed.TotalSeconds / totalTime.TotalSeconds) * 100.0;
                ProgressPercent = Math.Clamp(pct, 0.0, 100.0);
            }
            else
            {
                ProgressPercent = 50.0;
            }
        }
    }

    private void StartCountdownTimer()
    {
        if (IsFrozen) return;

        _cts = new CancellationTokenSource();
        _timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        _ = RunTimerLoopAsync(_timer, _cts.Token);
    }

    private void StopCountdownTimer()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        _timer?.Dispose();
        _timer = null;
    }

    private async Task RunTimerLoopAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                if (System.Windows.Application.Current?.Dispatcher is { } dispatcher && !dispatcher.CheckAccess())
                {
                    dispatcher.Invoke(UpdateCountdown);
                }
                else
                {
                    UpdateCountdown();
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    protected override void OnFrozen()
    {
        // 0% CPU khi game fullscreen
        StopCountdownTimer();
    }

    protected override void OnUnfrozen()
    {
        UpdateCountdown();
        StartCountdownTimer();
    }

    public override void Dispose()
    {
        StopCountdownTimer();
        _storageService.DataChanged -= OnStorageDataChanged;
        base.Dispose();
    }
}
