using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.UI.ViewModels;

namespace OmniWidget.Packs.Base.ViewModels;

public partial class StandByCalendarDayCellViewModel : ObservableObject
{
    [ObservableProperty]
    private int _dayNumber;

    [ObservableProperty]
    private string _dayText = "";

    [ObservableProperty]
    private DateTime _date;

    [ObservableProperty]
    private bool _isCurrentMonth;

    [ObservableProperty]
    private bool _isToday;

    [ObservableProperty]
    private bool _isSelected;

    public void Update(DateTime date, bool isCurrentMonth, bool isToday, bool isSelected)
    {
        Date = date;
        DayNumber = date.Day;
        DayText = date.Day.ToString(CultureInfo.InvariantCulture);
        IsCurrentMonth = isCurrentMonth;
        IsToday = isToday;
        IsSelected = isSelected;
    }
}

public partial class StandByCalendarWidgetViewModel : WidgetViewModelBase
{
    private static readonly CultureInfo VietnameseCulture = CultureInfo.GetCultureInfo("vi-VN");

    [ObservableProperty]
    private string _heroDayNumber = "1";

    [ObservableProperty]
    private string _heroWeekdayName = "Thứ Hai";

    [ObservableProperty]
    private string _heroMonthYearText = "Tháng 01, 2026";

    [ObservableProperty]
    private string _heroStatusTag = "HÔM NAY";

    [ObservableProperty]
    private bool _isHeroToday = true;

    [ObservableProperty]
    private string _currentDisplayMonthText = "Tháng 01, 2026";

    [ObservableProperty]
    private DateTime _currentMonth;

    [ObservableProperty]
    private DateTime _selectedDate;

    public ObservableCollection<StandByCalendarDayCellViewModel> DayCells { get; } = new();

    private PeriodicTimer? _rolloverTimer;
    private CancellationTokenSource? _cts;
    private DateTime _lastKnownToday;
    private bool _isDisposed;

    public StandByCalendarWidgetViewModel(IGamingModeService gamingModeService) : base(gamingModeService)
    {
        var now = DateTime.Today;
        _lastKnownToday = now;
        _selectedDate = now;
        _currentMonth = new DateTime(now.Year, now.Month, 1);

        // Preallocate exactly 42 lightweight cell viewmodels once to prevent ongoing allocations
        for (int i = 0; i < 42; i++)
        {
            DayCells.Add(new StandByCalendarDayCellViewModel());
        }

        RefreshGrid(now);
        StartRolloverTimer();
    }

    [RelayCommand]
    public void PreviousMonth()
    {
        CurrentMonth = CurrentMonth.AddMonths(-1);
        RefreshGrid();
    }

    [RelayCommand]
    public void NextMonth()
    {
        CurrentMonth = CurrentMonth.AddMonths(1);
        RefreshGrid();
    }

    [RelayCommand]
    public void GoToday()
    {
        var today = DateTime.Today;
        SelectedDate = today;
        CurrentMonth = new DateTime(today.Year, today.Month, 1);
        RefreshGrid(today);
    }

    [RelayCommand]
    public void SelectCell(StandByCalendarDayCellViewModel? cell)
    {
        if (cell == null) return;
        SelectedDate = cell.Date;

        // If user clicks a dimmed day in previous or next month, shift CurrentMonth
        if (!cell.IsCurrentMonth)
        {
            CurrentMonth = new DateTime(cell.Date.Year, cell.Date.Month, 1);
        }

        RefreshGrid();
    }

    public void RefreshGrid(DateTime? customToday = null)
    {
        var today = customToday ?? DateTime.Today;
        _lastKnownToday = today;

        var firstDay = new DateTime(CurrentMonth.Year, CurrentMonth.Month, 1);
        int dayOffset = ((int)firstDay.DayOfWeek + 6) % 7; // Monday = 0, ..., Sunday = 6
        var startDate = firstDay.AddDays(-dayOffset);

        for (int i = 0; i < 42; i++)
        {
            var cellDate = startDate.AddDays(i);
            bool isCurrentMonth = cellDate.Month == CurrentMonth.Month && cellDate.Year == CurrentMonth.Year;
            bool isToday = cellDate.Date == today.Date;
            bool isSelected = cellDate.Date == SelectedDate.Date;

            DayCells[i].Update(cellDate, isCurrentMonth, isToday, isSelected);
        }

        UpdateHeroInfo(today);
    }

    private void UpdateHeroInfo(DateTime today)
    {
        HeroDayNumber = SelectedDate.Day.ToString(CultureInfo.InvariantCulture);

        var dayName = VietnameseCulture.DateTimeFormat.GetDayName(SelectedDate.DayOfWeek);
        if (!string.IsNullOrEmpty(dayName) && char.IsLower(dayName[0]))
        {
            dayName = char.ToUpper(dayName[0], VietnameseCulture) + dayName[1..];
        }
        HeroWeekdayName = dayName;
        HeroMonthYearText = $"Tháng {SelectedDate.Month:D2}, {SelectedDate.Year}";
        IsHeroToday = SelectedDate.Date == today.Date;
        HeroStatusTag = IsHeroToday ? "HÔM NAY" : $"{SelectedDate:dd/MM/yyyy}";
        CurrentDisplayMonthText = $"Tháng {CurrentMonth.Month:D2}, {CurrentMonth.Year}";
    }

    private void StartRolloverTimer()
    {
        if (IsFrozen || _isDisposed) return;

        StopRolloverTimer();
        _cts = new CancellationTokenSource();
        // Low frequency 1-hour periodic timer purely to detect date change without burning CPU
        _rolloverTimer = new PeriodicTimer(TimeSpan.FromHours(1));
        _ = RunRolloverLoopAsync(_rolloverTimer, _cts.Token);
    }

    private void StopRolloverTimer()
    {
        try
        {
            _cts?.Cancel();
        }
        catch (ObjectDisposedException) { }

        _cts?.Dispose();
        _cts = null;

        _rolloverTimer?.Dispose();
        _rolloverTimer = null;
    }

    private async Task RunRolloverLoopAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                if (DateTime.Today != _lastKnownToday)
                {
                    RefreshGrid();
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    protected override void OnFrozen()
    {
        // 0% CPU khi Gaming Mode kích hoạt
        StopRolloverTimer();
    }

    protected override void OnUnfrozen()
    {
        // Cập nhật ngay khi thoát Game Mode và khởi động lại timer
        if (DateTime.Today != _lastKnownToday)
        {
            RefreshGrid();
        }
        StartRolloverTimer();
    }

    public override void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        StopRolloverTimer();
        base.Dispose();
        GC.SuppressFinalize(this);
    }
}
