using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.Packs.StudyAndLocal.Services;
using OmniWidget.UI.ViewModels;

namespace OmniWidget.Packs.StudyAndLocal.ViewModels;

public partial class LunarCalendarWidgetViewModel : WidgetViewModelBase
{
    [ObservableProperty]
    private string _solarDay = "01";

    [ObservableProperty]
    private string _solarMonthYear = "Tháng 1, 2026";

    [ObservableProperty]
    private string _solarDayOfWeek = "Thứ Bảy";

    [ObservableProperty]
    private string _lunarDateFormatted = "Ngày 1 tháng 1 Âm lịch";

    [ObservableProperty]
    private string _canChiYearFormatted = "Năm Bính Ngọ";

    [ObservableProperty]
    private string _canChiDayMonthFormatted = "Ngày Giáp Tý • Tháng Bính Dần";

    [ObservableProperty]
    private string _solarTermFormatted = "Tiết khí: Lập Xuân";

    [ObservableProperty]
    private string _holidayBadgeText = "";

    [ObservableProperty]
    private bool _hasHolidayBadge;

    [ObservableProperty]
    private string _reminderText = "";

    [ObservableProperty]
    private bool _hasReminder;

    private PeriodicTimer? _timer;
    private CancellationTokenSource? _cts;

    public LunarCalendarWidgetViewModel(IGamingModeService gamingModeService) : base(gamingModeService)
    {
        UpdateCalendar();
        StartTimer();
    }

    public void UpdateCalendar()
    {
        var now = DateTime.Now;
        var viCulture = CultureInfo.GetCultureInfo("vi-VN");

        SolarDay = now.ToString("dd");
        SolarMonthYear = now.ToString("MMMM, yyyy", viCulture);
        SolarDayOfWeek = viCulture.DateTimeFormat.GetDayName(now.DayOfWeek);

        var info = VietnameseLunarCalendar.GetLunarDate(now);

        string leapNotice = info.IsLeapMonth ? " (Nhuận)" : "";
        LunarDateFormatted = $"Ngày {info.Day} tháng {info.Month}{leapNotice} Âm lịch";
        CanChiYearFormatted = $"Năm {info.CanChiYear}";
        CanChiDayMonthFormatted = $"Ngày {info.CanChiDay} • Tháng {info.CanChiMonth}";
        SolarTermFormatted = $"Tiết khí: {info.SolarTerm}";

        if (!string.IsNullOrEmpty(info.SpecialDayName))
        {
            HolidayBadgeText = info.SpecialDayName;
            HasHolidayBadge = true;
            ReminderText = "";
            HasReminder = false;
        }
        else if (!string.IsNullOrEmpty(info.HolidayReminder))
        {
            HolidayBadgeText = "";
            HasHolidayBadge = false;
            ReminderText = info.HolidayReminder;
            HasReminder = true;
        }
        else
        {
            HolidayBadgeText = "";
            HasHolidayBadge = false;
            ReminderText = "";
            HasReminder = false;
        }
    }

    private void StartTimer()
    {
        if (IsFrozen) return;

        _cts = new CancellationTokenSource();
        // Cập nhật mỗi 60 giây để đảm bảo chính xác khi chuyển ngày
        _timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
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
                    dispatcher.Invoke(UpdateCalendar);
                }
                else
                {
                    UpdateCalendar();
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    protected override void OnFrozen()
    {
        // 0% CPU khi game fullscreen
        StopTimer();
    }

    protected override void OnUnfrozen()
    {
        UpdateCalendar();
        StartTimer();
    }

    public override void Dispose()
    {
        StopTimer();
        base.Dispose();
    }
}
