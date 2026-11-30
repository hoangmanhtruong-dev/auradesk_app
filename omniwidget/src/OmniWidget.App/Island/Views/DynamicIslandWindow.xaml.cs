using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Extensions.DependencyInjection;
using OmniWidget.App.Island.Models;
using OmniWidget.App.Island.ViewModels;
using OmniWidget.App.Island.Windowing;
using OmniWidget.App.Services;
using OmniWidget.Core.Windowing;
using WpfButtonBase = System.Windows.Controls.Primitives.ButtonBase;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;
using WpfMouseButtonEventArgs = System.Windows.Input.MouseButtonEventArgs;
using WpfPoint = System.Windows.Point;
using WpfScrollBar = System.Windows.Controls.Primitives.ScrollBar;
using WpfVisualTreeHelper = System.Windows.Media.VisualTreeHelper;

namespace OmniWidget.App.Island.Views;

/// <summary>
/// Cửa sổ hiển thị Dynamic Island trên Windows 11.
/// Chứa 4 bề mặt hiển thị trạng thái: Compact (180x36), Hover (206x42), Expanded (380x160), Split (432x160).
/// </summary>
public partial class DynamicIslandWindow : Window, IDynamicIslandWindow
{
    private const int WM_NCHITTEST = 0x0084;
    private const int HTTRANSPARENT = -1;
    private const double TopOffsetDips = 12.0;

    private static readonly TimeSpan TransitionDuration = TimeSpan.FromMilliseconds(220);
    private static readonly BackEase ScaleEaseOut = new() { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 };
    private static readonly QuarticEase OpacityEaseOut = new() { EasingMode = EasingMode.EaseOut };

    private readonly DynamicIslandViewModel _viewModel;
    private readonly IWindowService _windowService;

    private IntPtr _hwnd = IntPtr.Zero;
    private HwndSource? _hwndSource;
    private bool _isDisposed;

    /// <summary>
    /// Forward OpenControlCenterRequested add/remove to ViewModel.
    /// </summary>
    public event EventHandler? OpenControlCenterRequested
    {
        add => _viewModel.OpenControlCenterRequested += value;
        remove => _viewModel.OpenControlCenterRequested -= value;
    }

    /// <summary>
    /// Khởi tạo DynamicIslandWindow với ViewModel và WindowService được tiêm phụ thuộc.
    /// </summary>
    public DynamicIslandWindow(DynamicIslandViewModel vm, IWindowService windowService)
    {
        _viewModel = vm ?? throw new ArgumentNullException(nameof(vm));
        _windowService = windowService ?? throw new ArgumentNullException(nameof(windowService));

        DataContext = _viewModel;
        InitializeComponent();

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;

        MouseEnter += OnWindowMouseEnter;
        MouseLeave += OnWindowMouseLeave;
        MouseLeftButtonDown += OnWindowMouseLeftButtonDown;
    }

    /// <summary>
    /// Constructor không tham số phục vụ WPF XAML designer hoặc DI fallback.
    /// </summary>
    public DynamicIslandWindow()
        : this(
            App.Services.GetRequiredService<DynamicIslandViewModel>(),
            App.Services.GetRequiredService<IWindowService>())
    {
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        var helper = new WindowInteropHelper(this);
        _hwnd = helper.Handle;

        if (_hwnd != IntPtr.Zero)
        {
            // 1. Cấu hình Borderless
            _windowService.ConfigureBorderless(_hwnd);

            // 2. Ẩn khỏi Taskbar & Alt+Tab (WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE)
            _windowService.ConfigureAsToolWindow(_hwnd);

            // DO NOT AttachToDesktop - Dynamic Island floating at HWND_TOP/Topmost
            // Host is a fixed transparent WPF canvas; do not apply DWM frame, backdrop, or hardware rounded corners.

            // 3. Thêm HwndSource Hook cho thông điệp Win32 (WM_NCHITTEST)
            _hwndSource = HwndSource.FromHwnd(_hwnd);
            _hwndSource?.AddHook(HwndMessageHook);
        }

        // Đặt vị trí top-center ban đầu
        RecenterTopCenter();
    }

    private IntPtr HwndMessageHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_NCHITTEST)
        {
            // Trích xuất tọa độ màn hình có dấu từ lParam
            int rawLParam = lParam.ToInt32();
            short screenX = (short)(rawLParam & 0xFFFF);
            short screenY = (short)((rawLParam >> 16) & 0xFFFF);

            WpfPoint clientDip = PointFromScreen(new WpfPoint(screenX, screenY));

            bool isInteractive = IslandHitTestGeometry.IsInteractivePoint(
                _viewModel.CurrentState,
                clientDip.X,
                clientDip.Y,
                ActualWidth,
                ActualHeight);

            if (!isInteractive)
            {
                handled = true;
                return new IntPtr(HTTRANSPARENT);
            }

            // Bên trong vùng tương tác: để WPF tự nhiên xử lý hit-test bình thường
        }

        return IntPtr.Zero;
    }

    private void RecenterTopCenter()
    {
        Top = TopOffsetDips;

        double screenWidth = SystemParameters.PrimaryScreenWidth;
        double currentWidth = ActualWidth > 0 ? ActualWidth : Width;

        if (!double.IsNaN(currentWidth) && currentWidth > 0)
        {
            Left = Math.Max(0.0, (screenWidth - currentWidth) / 2.0);
        }
    }

    private void OnWindowMouseEnter(object sender, WpfMouseEventArgs e)
    {
        if (_viewModel.CurrentState == IslandDisplayState.Compact)
        {
            if (_viewModel.PeekCommand.CanExecute(null))
            {
                _viewModel.PeekCommand.Execute(null);
            }
        }
    }

    private void OnWindowMouseLeave(object sender, WpfMouseEventArgs e)
    {
        if (_viewModel.CurrentState == IslandDisplayState.Hover)
        {
            if (_viewModel.CollapseCommand.CanExecute(null))
            {
                _viewModel.CollapseCommand.Execute(null);
            }
        }
    }

    private void OnWindowMouseLeftButtonDown(object sender, WpfMouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject dep && IsInteractiveControl(dep))
        {
            return;
        }

        var state = _viewModel.CurrentState;
        if (state == IslandDisplayState.Compact ||
            state == IslandDisplayState.Hover ||
            state == IslandDisplayState.Expanded)
        {
            if (_viewModel.ToggleExpandedCommand.CanExecute(null))
            {
                _viewModel.ToggleExpandedCommand.Execute(null);
                e.Handled = true;
            }
        }
        else if (state == IslandDisplayState.Split)
        {
            // Trong Split mode, nếu click vào background của SplitMainSurface thì toggle về Compact
            if (e.OriginalSource is DependencyObject original &&
                SplitMainSurface != null &&
                IsDescendantOf(original, SplitMainSurface))
            {
                if (_viewModel.ToggleExpandedCommand.CanExecute(null))
                {
                    _viewModel.ToggleExpandedCommand.Execute(null);
                    e.Handled = true;
                }
            }
        }
    }

    private static bool IsInteractiveControl(DependencyObject dep)
    {
        DependencyObject? current = dep;
        while (current != null)
        {
            if (current is WpfButtonBase ||
                current is System.Windows.Controls.TextBox ||
                current is WpfScrollBar ||
                current is System.Windows.Controls.Slider ||
                current is System.Windows.Controls.ComboBox)
            {
                return true;
            }

            current = WpfVisualTreeHelper.GetParent(current);
        }
        return false;
    }

    private static bool IsDescendantOf(DependencyObject node, DependencyObject? parent)
    {
        if (parent == null) return false;
        DependencyObject? current = node;
        while (current != null)
        {
            if (current == parent) return true;
            current = WpfVisualTreeHelper.GetParent(current);
        }
        return false;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DynamicIslandViewModel.CurrentState))
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.InvokeAsync(ApplyStateTransition);
            }
            else
            {
                ApplyStateTransition();
            }
        }
        else if (e.PropertyName == nameof(DynamicIslandViewModel.IsMotionEnabled))
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.InvokeAsync(OnMotionSettingChanged);
            }
            else
            {
                OnMotionSettingChanged();
            }
        }
    }

    private FrameworkElement? GetActiveElement(IslandDisplayState state) => state switch
    {
        IslandDisplayState.Compact => CompactSurface,
        IslandDisplayState.Hover => HoverSurface,
        IslandDisplayState.Expanded => ExpandedSurface,
        IslandDisplayState.Split => SplitRootGrid,
        _ => null
    };

    private FrameworkElement[] GetAllStateRoots() =>
    [
        CompactSurface,
        HoverSurface,
        ExpandedSurface,
        SplitRootGrid
    ];

    private void OnMotionSettingChanged()
    {
        if (!_viewModel.IsMotionEnabled)
        {
            ClearAllRenderAnimations();
        }
    }

    private void ApplyStateTransition()
    {
        var active = GetActiveElement(_viewModel.CurrentState);

        if (_viewModel.IsMotionEnabled)
        {
            // Stop previous Opacity/ScaleX/ScaleY animations on all state roots and normalize inactive roots
            foreach (var root in GetAllStateRoots())
            {
                if (root == null) continue;

                root.BeginAnimation(OpacityProperty, null);
                if (root.RenderTransform is ScaleTransform st)
                {
                    st.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                    st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                    st.ScaleX = 1.0;
                    st.ScaleY = 1.0;
                }
                root.Opacity = 1.0;
            }

            if (active != null)
            {
                ScaleTransform activeScale;
                if (active.RenderTransform is ScaleTransform existingScale && !existingScale.IsFrozen)
                {
                    activeScale = existingScale;
                }
                else
                {
                    activeScale = new ScaleTransform(1.0, 1.0);
                    active.RenderTransform = activeScale;
                }

                // set active root scale=0.94 and opacity=0.72
                activeScale.ScaleX = 0.94;
                activeScale.ScaleY = 0.94;
                active.Opacity = 0.72;

                // animate ScaleX/ScaleY to 1 and Opacity to 1 over 220ms
                // BackEase EaseOut amplitude 0.25 for scale; QuarticEase EaseOut for opacity
                // event-driven once only; no repeating/auto-reverse/continuous animation
                var scaleAnimX = new DoubleAnimation(0.94, 1.0, TransitionDuration)
                {
                    EasingFunction = ScaleEaseOut,
                    FillBehavior = FillBehavior.HoldEnd
                };
                var scaleAnimY = new DoubleAnimation(0.94, 1.0, TransitionDuration)
                {
                    EasingFunction = ScaleEaseOut,
                    FillBehavior = FillBehavior.HoldEnd
                };
                var opacityAnim = new DoubleAnimation(0.72, 1.0, TransitionDuration)
                {
                    EasingFunction = OpacityEaseOut,
                    FillBehavior = FillBehavior.HoldEnd
                };

                activeScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnimX);
                activeScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnimY);
                active.BeginAnimation(OpacityProperty, opacityAnim);
            }
        }
        else
        {
            // If IsMotionEnabled=false or Gaming Mode freezes:
            // clear all active render animations immediately and set active surface scale/opacity=1 without animation
            ClearAllRenderAnimations();
        }
    }

    private void ClearAllRenderAnimations()
    {
        foreach (var root in GetAllStateRoots())
        {
            if (root == null) continue;

            root.BeginAnimation(OpacityProperty, null);
            if (root.RenderTransform is ScaleTransform st)
            {
                st.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                st.ScaleX = 1.0;
                st.ScaleY = 1.0;
            }
            root.Opacity = 1.0;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);

        if (_isDisposed) return;
        _isDisposed = true;

        // 1. Dừng và giải phóng toàn bộ animation đang chạy
        ClearAllRenderAnimations();

        // 2. Gỡ bỏ HwndSource Hook
        if (_hwndSource != null)
        {
            try
            {
                _hwndSource.RemoveHook(HwndMessageHook);
            }
            catch
            {
                // Ignore during shutdown
            }
            _hwndSource = null;
        }

        _hwnd = IntPtr.Zero;

        // 3. Hủy đăng ký sự kiện ViewModel & Window/Surface events
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;

        MouseEnter -= OnWindowMouseEnter;
        MouseLeave -= OnWindowMouseLeave;
        MouseLeftButtonDown -= OnWindowMouseLeftButtonDown;

        // 4. DataContext = null & Dispose ViewModel idempotently
        DataContext = null;
        _viewModel.Dispose();
    }
}
