using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.UI.ViewModels;

namespace OmniWidget.Packs.Base.ViewModels;

public partial class DigitalClockWidgetViewModel : WidgetViewModelBase
{
    [ObservableProperty]
    private string _timeHoursMinutes = "00:00";

    [ObservableProperty]
    private string _timeSeconds = ":00";

    [ObservableProperty]
    private string _dayOfWeek = "Thứ Bảy";

    [ObservableProperty]
    private string _formattedDate = "14/11/2026";

    [ObservableProperty]
    private string _locationName = "Ho Chi Minh";

    [ObservableProperty]
    private double _sunProgressPercentage = 0.5;

    [ObservableProperty]
    private double _sunXOffsetDip = 15.5;

    [ObservableProperty]
    private double _sunYOffsetDip = 0.5;

    [ObservableProperty]
    private bool _isSunVisible = true;

    [ObservableProperty]
    private string _formattedLumenDate = "SAT · NOVEMBER 14, 2026";

    [ObservableProperty]
    private bool _is24HourFormat = true;

    [ObservableProperty]
    private string _timeFormatLabel = "24H";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTick1Active))]
    [NotifyPropertyChangedFor(nameof(IsTick2Active))]
    [NotifyPropertyChangedFor(nameof(IsTick3Active))]
    [NotifyPropertyChangedFor(nameof(IsTick4Active))]
    [NotifyPropertyChangedFor(nameof(IsTick5Active))]
    [NotifyPropertyChangedFor(nameof(IsTick6Active))]
    private int _secondsProgress;

    public bool IsTick1Active => SecondsProgress >= 0;
    public bool IsTick2Active => SecondsProgress >= 10;
    public bool IsTick3Active => SecondsProgress >= 20;
    public bool IsTick4Active => SecondsProgress >= 30;
    public bool IsTick5Active => SecondsProgress >= 40;
    public bool IsTick6Active => SecondsProgress >= 50;

    private PeriodicTimer? _timer;
    private CancellationTokenSource? _cts;
    private DateTime _lastDateTime;

    public DigitalClockWidgetViewModel(IGamingModeService gamingModeService) : base(gamingModeService)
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

    private void StartClockTimer()
    {
        if (IsFrozen) return;

        _cts = new CancellationTokenSource();
        _timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        _ = RunClockLoopAsync(_timer, _cts.Token);
    }

    private void StopClockTimer()
    {
        _cts?.Cancel();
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

    public void UpdateTime(DateTime? customNow = null)
    {
        _lastDateTime = customNow ?? DateTime.Now;
        var now = _lastDateTime;
        TimeHoursMinutes = now.ToString(Is24HourFormat ? "HH:mm" : "hh:mm");
        TimeSeconds = now.ToString(":ss");
        SecondsProgress = now.Second;

        var viCulture = CultureInfo.GetCultureInfo("vi-VN");
        var dayName = viCulture.DateTimeFormat.GetDayName(now.DayOfWeek);
        if (!string.IsNullOrEmpty(dayName) && char.IsLower(dayName[0]))
        {
            dayName = char.ToUpper(dayName[0], viCulture) + dayName[1..];
        }
        DayOfWeek = dayName;
        FormattedDate = now.ToString("dd MMMM, yyyy", viCulture);

        // Lumen Sun Arc & Format
        double hourFraction = now.Hour + now.Minute / 60.0 + now.Second / 3600.0;
        if (hourFraction >= 6.0 && hourFraction <= 18.0)
        {
            SunProgressPercentage = (hourFraction - 6.0) / 12.0;
            IsSunVisible = true;
        }
        else
        {
            // Night: moon/subtle arc
            SunProgressPercentage = hourFraction < 6.0 
                ? (hourFraction + 6.0) / 12.0 
                : (hourFraction - 18.0) / 12.0;
            IsSunVisible = false;
        }

        var enCulture = CultureInfo.InvariantCulture;
        FormattedLumenDate = $"{now.ToString("ddd", enCulture).ToUpperInvariant()} · {now.ToString("MMMM dd, yyyy", enCulture)}";

        // Dynamic position along the 36x20 horizon arc (Path M 2,17 A 16,16 0 0 1 34,17)
        double progress = Math.Clamp(SunProgressPercentage, 0.0, 1.0);
        double theta = progress * Math.PI;
        double sunCenterX = 18.0 - 16.0 * Math.Cos(theta);
        double sunCenterY = 17.0 - 14.0 * Math.Sin(theta);
        SunXOffsetDip = Math.Clamp(sunCenterX - 2.5, 0.0, 31.0);
        SunYOffsetDip = Math.Clamp(sunCenterY - 2.5, 0.0, 15.0);
    }

    protected override void OnFrozen()
    {
        // 0% CPU khi chơi game hoặc fullscreen
        StopClockTimer();
    }

    protected override void OnUnfrozen()
    {
        // Khôi phục giờ chính xác ngay khi thoát fullscreen
        UpdateTime();
        StartClockTimer();
    }

    public override void Dispose()
    {
        StopClockTimer();
        base.Dispose();
    }
}
