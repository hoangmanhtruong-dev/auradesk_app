using System;
using System.ComponentModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OmniWidget.App.Island.Models;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.Packs.StudyAndLocal.Services;
using OmniWidget.UI.ViewModels;

namespace OmniWidget.App.Island.ViewModels;

/// <summary>
/// ViewModel state machine điều khiển trạng thái hiển thị, chuyển đổi ngữ cảnh hoạt động và dữ liệu hiển thị
/// của hệ sinh thái Dynamic Island trên Windows 11.
/// Tuân thủ quy tắc 0% CPU khi Fullscreen và Zero Memory Leak theo AGENTS.md.
/// </summary>
public partial class DynamicIslandViewModel : WidgetViewModelBase
{
    private DispatcherTimer? _minuteTimer;
    private bool _isDisposed;

    private int _pomodoroRemainingMinutes = 25;
    private int _pomodoroTotalMinutes = 25;

    #region State & Dimension Properties

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TargetWidth))]
    [NotifyPropertyChangedFor(nameof(TargetHeight))]
    private IslandDisplayState _currentState = IslandDisplayState.Compact;

    [ObservableProperty]
    private IslandActivityType _primaryActivity = IslandActivityType.None;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSecondaryActivity))]
    private IslandActivityType _secondaryActivity = IslandActivityType.None;

    public bool HasSecondaryActivity => SecondaryActivity != IslandActivityType.None;

    [ObservableProperty]
    private bool _isMotionEnabled = true;

    public double TargetWidth => CurrentState switch
    {
        IslandDisplayState.Compact => IslandDimensions.CompactWidth,
        IslandDisplayState.Hover => IslandDimensions.HoverWidth,
        IslandDisplayState.Expanded => IslandDimensions.ExpandedWidth,
        IslandDisplayState.Split => IslandDimensions.SplitWidth,
        _ => IslandDimensions.CompactWidth
    };

    public double TargetHeight => CurrentState switch
    {
        IslandDisplayState.Compact => IslandDimensions.CompactHeight,
        IslandDisplayState.Hover => IslandDimensions.HoverHeight,
        IslandDisplayState.Expanded => IslandDimensions.ExpandedHeight,
        IslandDisplayState.Split => IslandDimensions.SplitHeight,
        _ => IslandDimensions.CompactHeight
    };

    /// <summary>
    /// Cho biết DispatcherTimer cập nhật phút hiện có đang chạy hay không.
    /// </summary>
    public bool IsMinuteTimerActive => _minuteTimer?.IsEnabled == true;

    #endregion

    #region Mock Activity Data

    // Time & Lunar (Study / Standby)
    [ObservableProperty]
    private string _currentTimeText = "12:00";

    [ObservableProperty]
    private string _lunarDate = "Ngày 1 tháng 1 Âm lịch";

    [ObservableProperty]
    private string _nextClass = "Kiến trúc máy tính";

    [ObservableProperty]
    private string _room = "Phòng B1-204";

    [ObservableProperty]
    private string _countdown = "45m";

    // Media Mock
    [ObservableProperty]
    private string _mediaTitle = "Nàng Thơ";

    [ObservableProperty]
    private string _mediaArtist = "Hoàng Dũng";

    [ObservableProperty]
    private bool _isMediaPlaying = true;

    [ObservableProperty]
    private double _mediaProgress = 0.42;

    // Pomodoro Mock
    [ObservableProperty]
    private int _pomodoroRemainingMinutesProperty = 25;

    [ObservableProperty]
    private double _pomodoroProgress = 1.0;

    // PC Metrics Sample
    [ObservableProperty]
    private double _cpuUsage = 18.0;

    [ObservableProperty]
    private double _gpuUsage = 24.0;

    [ObservableProperty]
    private double _ramUsage = 42.0;

    // Finance Sample
    [ObservableProperty]
    private string _financeSymbol = "VN-INDEX";

    [ObservableProperty]
    private string _financePrice = "1,280.50";

    [ObservableProperty]
    private string _financeDelta = "+0.85%";

    #endregion

    #region Events & Callbacks

    /// <summary>
    /// Raised when OpenControlCenterCommand executes.
    /// </summary>
    public event EventHandler? OpenControlCenterRequested;

    #endregion

    public DynamicIslandViewModel(IGamingModeService gamingModeService) : base(gamingModeService)
    {
        RefreshTime();
        UpdatePomodoroPresentation();

        // Start minute timer once during construction if not frozen
        if (!IsFrozen)
        {
            StartMinuteTimer();
        }
    }

    #region State Transition Commands

    /// <summary>
    /// Peek: Compact -> Hover.
    /// </summary>
    [RelayCommand]
    public void Peek()
    {
        if (CurrentState == IslandDisplayState.Compact)
        {
            CurrentState = IslandDisplayState.Hover;
        }
    }

    /// <summary>
    /// Collapse: returns to Compact.
    /// </summary>
    [RelayCommand]
    public void Collapse()
    {
        CurrentState = IslandDisplayState.Compact;
    }

    /// <summary>
    /// Toggles between Expanded and Compact.
    /// If currently in Split, toggles to Compact.
    /// </summary>
    [RelayCommand]
    public void ToggleExpanded()
    {
        if (CurrentState == IslandDisplayState.Expanded)
        {
            CurrentState = IslandDisplayState.Compact;
        }
        else
        {
            CurrentState = IslandDisplayState.Expanded;
        }
    }

    /// <summary>
    /// Activates primary activity.
    /// </summary>
    [RelayCommand]
    public void ActivateActivity(IslandActivityType activity)
    {
        if (!Enum.IsDefined(typeof(IslandActivityType), activity))
        {
            throw new InvalidEnumArgumentException(nameof(activity), (int)activity, typeof(IslandActivityType));
        }

        PrimaryActivity = activity;

        if (activity == IslandActivityType.None)
        {
            if (SecondaryActivity != IslandActivityType.None)
            {
                // Promote secondary to primary
                PrimaryActivity = SecondaryActivity;
                SecondaryActivity = IslandActivityType.None;
                if (CurrentState == IslandDisplayState.Split)
                {
                    CurrentState = IslandDisplayState.Expanded;
                }
            }
            else
            {
                if (CurrentState == IslandDisplayState.Split)
                {
                    CurrentState = IslandDisplayState.Expanded;
                }
            }
        }
        else if (SecondaryActivity != IslandActivityType.None)
        {
            CurrentState = IslandDisplayState.Split;
        }
    }

    /// <summary>
    /// Sets secondary activity. Enters Split state only when secondary != None and primary != None.
    /// </summary>
    [RelayCommand]
    public void SetSecondaryActivity(IslandActivityType activity)
    {
        if (!Enum.IsDefined(typeof(IslandActivityType), activity))
        {
            throw new InvalidEnumArgumentException(nameof(activity), (int)activity, typeof(IslandActivityType));
        }

        if (activity == IslandActivityType.None)
        {
            ClearSecondaryActivity();
            return;
        }

        SecondaryActivity = activity;

        // Split state exists only when secondary activity != None and primary != None
        if (PrimaryActivity != IslandActivityType.None)
        {
            CurrentState = IslandDisplayState.Split;
        }
    }

    /// <summary>
    /// Clears secondary activity. Clearing secondary returns Expanded if currently Split.
    /// </summary>
    [RelayCommand]
    public void ClearSecondaryActivity()
    {
        SecondaryActivity = IslandActivityType.None;
        if (CurrentState == IslandDisplayState.Split)
        {
            CurrentState = IslandDisplayState.Expanded;
        }
    }

    /// <summary>
    /// Raises OpenControlCenterRequested event.
    /// </summary>
    [RelayCommand]
    public void OpenControlCenter()
    {
        OpenControlCenterRequested?.Invoke(this, EventArgs.Empty);
    }

    #endregion

    #region Mock Interaction Commands

    /// <summary>
    /// Toggles media play/pause state.
    /// </summary>
    [RelayCommand]
    public void ToggleMediaPlayback()
    {
        IsMediaPlaying = !IsMediaPlaying;
    }

    /// <summary>
    /// Adds 5 minutes to Pomodoro timer.
    /// </summary>
    [RelayCommand]
    public void AddPomodoroFiveMinutes()
    {
        _pomodoroRemainingMinutes += 5;
        _pomodoroTotalMinutes = Math.Max(_pomodoroTotalMinutes, _pomodoroRemainingMinutes);
        UpdatePomodoroPresentation();
    }

    /// <summary>
    /// Resets Pomodoro timer to 25 minutes.
    /// </summary>
    [RelayCommand]
    public void ResetPomodoro()
    {
        _pomodoroRemainingMinutes = 25;
        _pomodoroTotalMinutes = 25;
        UpdatePomodoroPresentation();
    }

    #endregion

    #region Minute Precision Updates & Performance Control

    /// <summary>
    /// Expose manual RefreshTime method for deterministic tests and minute updates.
    /// </summary>
    public void RefreshTime()
    {
        var now = DateTime.Now;
        CurrentTimeText = now.ToString("HH:mm");

        try
        {
            var lunar = VietnameseLunarCalendar.GetLunarDate(now);
            string leapNotice = lunar.IsLeapMonth ? " (Nhuận)" : "";
            LunarDate = $"Ngày {lunar.Day} tháng {lunar.Month}{leapNotice} Âm lịch";
        }
        catch
        {
            LunarDate = "Ngày 15 tháng 1 Âm lịch";
        }
    }

    private void UpdatePomodoroPresentation()
    {
        PomodoroRemainingMinutesProperty = _pomodoroRemainingMinutes;
        PomodoroProgress = _pomodoroTotalMinutes > 0
            ? Math.Clamp((double)_pomodoroRemainingMinutes / _pomodoroTotalMinutes, 0.0, 1.0)
            : 0.0;
    }

    private void StartMinuteTimer()
    {
        if (IsFrozen || _isDisposed) return;

        if (_minuteTimer == null)
        {
            _minuteTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMinutes(1)
            };
            _minuteTimer.Tick += OnMinuteTimerTick;
        }

        if (!_minuteTimer.IsEnabled)
        {
            _minuteTimer.Start();
        }
    }

    private void StopMinuteTimer()
    {
        if (_minuteTimer != null && _minuteTimer.IsEnabled)
        {
            _minuteTimer.Stop();
        }
    }

    private void StopAndCleanupTimer()
    {
        if (_minuteTimer != null)
        {
            _minuteTimer.Stop();
            _minuteTimer.Tick -= OnMinuteTimerTick;
            _minuteTimer = null;
        }
    }

    private void OnMinuteTimerTick(object? sender, EventArgs e)
    {
        RefreshTime();
    }

    protected override void OnFrozen()
    {
        // 0% CPU on gaming / fullscreen: stop timer immediately and disable motion
        StopMinuteTimer();
        IsMotionEnabled = false;
    }

    protected override void OnUnfrozen()
    {
        // On exit fullscreen: restart timer without duplicates and enable motion
        RefreshTime();
        StartMinuteTimer();
        IsMotionEnabled = true;
    }

    public override void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        StopAndCleanupTimer();
        OpenControlCenterRequested = null;

        base.Dispose();
        GC.SuppressFinalize(this);
    }

    #endregion
}
