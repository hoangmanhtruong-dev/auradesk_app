using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.UI.ViewModels;

namespace OmniWidget.Packs.Base.ViewModels;

public partial class StandByClockXLWidgetViewModel : WidgetViewModelBase
{
    private static readonly CultureInfo VietnameseCulture = CultureInfo.GetCultureInfo("vi-VN");

    [ObservableProperty]
    private string _timeHoursMinutes = "00:00";

    [ObservableProperty]
    private string _timeSeconds = ":00";

    [ObservableProperty]
    private string _amPmDesignator = "";

    [ObservableProperty]
    private string _dayOfWeek = "Thứ Bảy";

    [ObservableProperty]
    private string _formattedDate = "14 tháng 11, 2026";

    [ObservableProperty]
    private string _fullDateVietnamese = "Thứ Bảy, 14 tháng 11, 2026";

    [ObservableProperty]
    private bool _is24HourFormat = true;

    [ObservableProperty]
    private string _timeFormatLabel = "24H";

    [ObservableProperty]
    private int _secondsProgress;

    private PeriodicTimer? _timer;
    private CancellationTokenSource? _cts;
    private DateTime _lastDateTime;
    private bool _isDisposed;

    public StandByClockXLWidgetViewModel(IGamingModeService gamingModeService) : base(gamingModeService)
    {
        _is24HourFormat = true;
        _timeFormatLabel = "24H";
        UpdateTime();
        StartClockTimer();
    }

    [RelayCommand]
    public void ToggleTimeFormat()
    {
        Is24HourFormat = !Is24HourFormat;
        TimeFormatLabel = Is24HourFormat ? "24H" : "12H";
        UpdateTime(_lastDateTime);
    }

    public void UpdateTime(DateTime? customNow = null)
    {
        _lastDateTime = customNow ?? DateTime.Now;
        var now = _lastDateTime;

        TimeHoursMinutes = now.ToString(Is24HourFormat ? "HH:mm" : "hh:mm", CultureInfo.InvariantCulture);
        TimeSeconds = now.ToString(":ss", CultureInfo.InvariantCulture);
        AmPmDesignator = Is24HourFormat ? "" : now.ToString("tt", VietnameseCulture).ToUpperInvariant();
        SecondsProgress = now.Second;

        var dayName = VietnameseCulture.DateTimeFormat.GetDayName(now.DayOfWeek);
        if (!string.IsNullOrEmpty(dayName) && char.IsLower(dayName[0]))
        {
            dayName = char.ToUpper(dayName[0], VietnameseCulture) + dayName[1..];
        }
        DayOfWeek = dayName;
        FormattedDate = $"{now.Day:D2} tháng {now.Month:D2}, {now.Year}";
        FullDateVietnamese = $"{dayName}, {now.Day:D2} tháng {now.Month:D2}, {now.Year}";
    }

    private void StartClockTimer()
    {
        if (IsFrozen || _isDisposed) return;

        StopClockTimer();
        _cts = new CancellationTokenSource();
        _timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        _ = RunClockLoopAsync(_timer, _cts.Token);
    }

    private void StopClockTimer()
    {
        try
        {
            _cts?.Cancel();
        }
        catch (ObjectDisposedException) { }

        _cts?.Dispose();
        _cts = null;

        _timer?.Dispose();
        _timer = null;
    }

    private async Task RunClockLoopAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                UpdateTime();
            }
        }
        catch (OperationCanceledException) { }
    }

    protected override void OnFrozen()
    {
        // Khi game fullscreen hoặc chế độ tiết kiệm tài nguyên kích hoạt: dừng timer hoàn toàn về 0% CPU
        StopClockTimer();
    }

    protected override void OnUnfrozen()
    {
        // Ngay khi thoát fullscreen: cập nhật giờ lập tức và kích hoạt lại timer 1s
        UpdateTime();
        StartClockTimer();
    }

    public override void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        StopClockTimer();
        base.Dispose();
        GC.SuppressFinalize(this);
    }
}
