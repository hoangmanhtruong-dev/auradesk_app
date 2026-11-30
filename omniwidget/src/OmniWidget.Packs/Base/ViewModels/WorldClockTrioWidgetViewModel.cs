using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.UI.ViewModels;

namespace OmniWidget.Packs.Base.ViewModels;

public partial class WorldClockCityItem : ObservableObject
{
    public string CityName { get; }
    public bool IsLocal { get; }

    [ObservableProperty]
    private string _timeFormatted = "00:00";

    [ObservableProperty]
    private double _hourAngle;

    [ObservableProperty]
    private double _minuteAngle;

    [ObservableProperty]
    private string _dayDelta = "Hôm nay";

    [ObservableProperty]
    private string _offsetLabel = "0H";

    public WorldClockCityItem(string cityName, bool isLocal)
    {
        CityName = cityName;
        IsLocal = isLocal;
    }
}

public partial class WorldClockTrioWidgetViewModel : WidgetViewModelBase
{
    [ObservableProperty]
    private WorldClockCityItem _hanoi = new("HÀ NỘI", true);

    [ObservableProperty]
    private WorldClockCityItem _tokyo = new("TOKYO", false);

    [ObservableProperty]
    private WorldClockCityItem _newYork = new("NEW YORK", false);

    public string HanoiTimeFormatted => Hanoi.TimeFormatted;
    public double HanoiHourAngle => Hanoi.HourAngle;
    public double HanoiMinuteAngle => Hanoi.MinuteAngle;
    public string HanoiDayDelta => Hanoi.DayDelta;

    public string TokyoTimeFormatted => Tokyo.TimeFormatted;
    public double TokyoHourAngle => Tokyo.HourAngle;
    public double TokyoMinuteAngle => Tokyo.MinuteAngle;
    public string TokyoDayDelta => Tokyo.DayDelta;

    public string NewYorkTimeFormatted => NewYork.TimeFormatted;
    public double NewYorkHourAngle => NewYork.HourAngle;
    public double NewYorkMinuteAngle => NewYork.MinuteAngle;
    public string NewYorkDayDelta => NewYork.DayDelta;

    public IReadOnlyList<WorldClockCityItem> Cities => new[] { Hanoi, Tokyo, NewYork };

    private PeriodicTimer? _timer;
    private CancellationTokenSource? _cts;
    private DateTime? _lastUtcTime;
    private bool _isDisposed;

    public WorldClockTrioWidgetViewModel(IGamingModeService gamingModeService) : base(gamingModeService)
    {
        UpdateTime();
        StartClockTimer();
    }

    public static DateTime GetZonedTime(string windowsId, string ianaId, TimeSpan fallbackOffset, DateTime utcNow)
    {
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(windowsId);
            return TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz);
        }
        catch
        {
            try
            {
                var tz = TimeZoneInfo.FindSystemTimeZoneById(ianaId);
                return TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz);
            }
            catch
            {
                return utcNow + fallbackOffset;
            }
        }
    }

    public void UpdateTime(DateTime? customUtc = null)
    {
        _lastUtcTime = customUtc ?? DateTime.UtcNow;
        var utcNow = _lastUtcTime.Value;

        // Hà Nội (UTC+7, SE Asia Standard Time)
        var hanoiTime = GetZonedTime("SE Asia Standard Time", "Asia/Bangkok", TimeSpan.FromHours(7), utcNow);
        // Tokyo (UTC+9, Tokyo Standard Time)
        var tokyoTime = GetZonedTime("Tokyo Standard Time", "Asia/Tokyo", TimeSpan.FromHours(9), utcNow);
        // New York (UTC-5/UTC-4, Eastern Standard Time)
        var newYorkTime = GetZonedTime("Eastern Standard Time", "America/New_York", TimeSpan.FromHours(-5), utcNow);

        UpdateCity(Hanoi, hanoiTime, hanoiTime);
        UpdateCity(Tokyo, tokyoTime, hanoiTime);
        UpdateCity(NewYork, newYorkTime, hanoiTime);

        OnPropertyChanged(nameof(HanoiTimeFormatted));
        OnPropertyChanged(nameof(HanoiHourAngle));
        OnPropertyChanged(nameof(HanoiMinuteAngle));
        OnPropertyChanged(nameof(HanoiDayDelta));

        OnPropertyChanged(nameof(TokyoTimeFormatted));
        OnPropertyChanged(nameof(TokyoHourAngle));
        OnPropertyChanged(nameof(TokyoMinuteAngle));
        OnPropertyChanged(nameof(TokyoDayDelta));

        OnPropertyChanged(nameof(NewYorkTimeFormatted));
        OnPropertyChanged(nameof(NewYorkHourAngle));
        OnPropertyChanged(nameof(NewYorkMinuteAngle));
        OnPropertyChanged(nameof(NewYorkDayDelta));
        OnPropertyChanged(nameof(Cities));
    }

    private static void UpdateCity(WorldClockCityItem city, DateTime cityTime, DateTime localReferenceTime)
    {
        city.TimeFormatted = cityTime.ToString("HH:mm", CultureInfo.InvariantCulture);

        double minute = cityTime.Minute;
        double hour = cityTime.Hour % 12;

        city.MinuteAngle = minute * 6.0;
        city.HourAngle = (hour + minute / 60.0) * 30.0;

        int deltaDays = (cityTime.Date - localReferenceTime.Date).Days;
        city.DayDelta = deltaDays switch
        {
            0 => "Hôm nay",
            -1 => "Hôm qua",
            1 => "Ngày mai",
            < -1 => $"{deltaDays} ngày",
            > 1 => $"+{deltaDays} ngày"
        };

        int diffHours = (int)Math.Round((cityTime - localReferenceTime).TotalHours);
        city.OffsetLabel = diffHours == 0 ? "0H" : (diffHours > 0 ? $"+{diffHours}H" : $"{diffHours}H");
    }

    private void StartClockTimer()
    {
        if (IsFrozen || _isDisposed) return;

        StopClockTimer();
        _cts = new CancellationTokenSource();
        // Update aligned once per minute (60 seconds)
        _timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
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
        // Gaming Mode Fullscreen: ngắt timer hoàn toàn để đạt 0.0% CPU
        StopClockTimer();
    }

    protected override void OnUnfrozen()
    {
        // Phục hồi: Cập nhật giờ ngay lập tức và khởi động lại timer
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
