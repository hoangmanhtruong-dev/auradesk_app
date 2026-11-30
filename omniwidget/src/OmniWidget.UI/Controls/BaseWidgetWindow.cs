using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using OmniWidget.Core.Input;
using OmniWidget.Core.Models;
using OmniWidget.Core.Snapping;
using OmniWidget.Core.Storage;
using OmniWidget.Core.Windowing;
using OmniWidget.UI.Themes;

namespace OmniWidget.UI.Controls;

public class BaseWidgetWindow : Window
{
    private static readonly Brush DefaultShellBorderBrush = FrozenSolidColorBrushPool.GetBrush(40, 255, 255, 255);
    private static readonly Brush DefaultPulseBorderBrush = FrozenSolidColorBrushPool.GetBrush(255, 0, 229, 255);
    private static readonly Brush ToolbarBackgroundBrush = FrozenSolidColorBrushPool.GetBrush(220, 24, 24, 30);
    private static readonly Brush ToolbarBorderBrush = FrozenSolidColorBrushPool.GetBrush(60, 255, 255, 255);
    private static readonly Brush ToolbarButtonForegroundBrush = Brushes.White;
    private static readonly Brush ToolbarButtonBackgroundBrush = Brushes.Transparent;

    private static readonly DoubleAnimation FrozenHoverEnterAnimation = CreateFrozenDoubleAnimation(
        to: 1.0,
        from: null,
        durationMs: 150,
        autoReverse: false,
        new QuadraticEase { EasingMode = EasingMode.EaseOut });

    private static readonly DoubleAnimation FrozenHoverLeaveAnimation = CreateFrozenDoubleAnimation(
        to: 0.0,
        from: null,
        durationMs: 200,
        autoReverse: false,
        new QuadraticEase { EasingMode = EasingMode.EaseIn });

    private static readonly DoubleAnimation FrozenPulseAnimation = CreateFrozenDoubleAnimation(
        to: 1.0,
        from: 0.0,
        durationMs: 200,
        autoReverse: true,
        new QuadraticEase { EasingMode = EasingMode.EaseOut });


    private static DoubleAnimation CreateFrozenDoubleAnimation(
        double to,
        double? from,
        int durationMs,
        bool autoReverse,
        IEasingFunction easing)
    {
        var anim = new DoubleAnimation
        {
            To = to,
            Duration = TimeSpan.FromMilliseconds(durationMs),
            AutoReverse = autoReverse,
            EasingFunction = easing
        };
        if (from.HasValue)
        {
            anim.From = from.Value;
        }
        if (anim.CanFreeze)
        {
            anim.Freeze();
        }
        return anim;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    private readonly IWindowService _windowService;
    private readonly ISnappingEngine _snappingEngine;
    private readonly IWidgetStorageService _storageService;
    private readonly IGlobalShortcutService _shortcutService;
    private readonly IThemeManager _themeManager;
    private Func<IEnumerable<WidgetPosition>>? _otherWidgetsProvider;

    public string WidgetId { get; }
    public WidgetSize SizeCategory { get; }

    private IntPtr _hwnd = IntPtr.Zero;
    private bool _isGhostMode;
    private bool _isPositionLocked;
    private bool _isWrappingContent;

    // Visual Elements
    private Grid? _rootGrid;
    private Border? _shellBorder;
    private ContentPresenter? _contentPresenter;
    private Border? _pulseBorder;
    private Border? _hoverToolbar;
    private TextBlock? _lockButtonText;

    public bool IsGhostMode => _isGhostMode;
    public bool IsPositionLocked => _isPositionLocked;
    public IThemeManager ThemeManager => _themeManager;

    public event EventHandler<bool>? GhostModeChanged;
    public event EventHandler<bool>? LockPositionChanged;

    public BaseWidgetWindow(
        string widgetId,
        WidgetSize sizeCategory,
        IWindowService windowService,
        ISnappingEngine snappingEngine,
        IWidgetStorageService storageService,
        IGlobalShortcutService shortcutService,
        IThemeManager? themeManager = null)
    {
        WidgetId = widgetId;
        SizeCategory = sizeCategory;
        _windowService = windowService;
        _snappingEngine = snappingEngine;
        _storageService = storageService;
        _shortcutService = shortcutService;
        _themeManager = themeManager ?? new ThemeManager();

        // 1. Cấu hình cửa sổ không viền, trong suốt, hỗ trợ bo góc phần cứng
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false; // Ẩn khỏi Taskbar và Alt+Tab
        ResizeMode = ResizeMode.NoResize;
        Topmost = false; // Neo ở tầng Desktop (không đè lên các ứng dụng làm việc)

        var (wDip, hDip) = sizeCategory.GetDimensions();
        Width = wDip;
        Height = hDip;

        InitializeVisualStructure();

        MouseLeftButtonDown += OnMouseLeftButtonDown;
        _themeManager.ThemeChanged += OnThemeChanged;
    }

    public void SetOtherWidgetsProvider(Func<IEnumerable<WidgetPosition>> provider)
    {
        _otherWidgetsProvider = provider;
    }

    private void InitializeVisualStructure()
    {
        _rootGrid = new Grid();

        // Lớp vỏ viền bao bọc (Shell) có bo góc phù hợp
        double cornerRadius = SizeCategory == WidgetSize.Small ? 8.0 : 12.0;
        _shellBorder = new Border
        {
            CornerRadius = new CornerRadius(cornerRadius),
            BorderThickness = new Thickness(1),
            BorderBrush = DefaultShellBorderBrush,
            Background = Brushes.Transparent,
            ClipToBounds = true
        };
        Panel.SetZIndex(_shellBorder, 0);

        _contentPresenter = new ContentPresenter();
        _shellBorder.Child = _contentPresenter;
        _rootGrid.Children.Add(_shellBorder);

        // Viền nháy phát sáng (Pulse Effect) và mini Overlay Toolbar được tạo lazily khi cần

        _isWrappingContent = true;
        Content = _rootGrid;
        _isWrappingContent = false;
    }

    private Border EnsurePulseBorder()
    {
        if (_pulseBorder != null) return _pulseBorder;

        var colors = _themeManager.GetCurrentColors();
        double cornerRadius = colors.CornerRadiusDip;

        _pulseBorder = new Border
        {
            CornerRadius = new CornerRadius(cornerRadius),
            BorderThickness = new Thickness(2),
            BorderBrush = DefaultPulseBorderBrush, // Cyan Neon
            Opacity = 0.0,
            IsHitTestVisible = false
        };
        Panel.SetZIndex(_pulseBorder, 500);

        if (_rootGrid != null && !_rootGrid.Children.Contains(_pulseBorder))
        {
            _rootGrid.Children.Add(_pulseBorder);
        }

        return _pulseBorder;
    }

    private Border? EnsureHoverToolbar()
    {
        if (_hoverToolbar != null) return _hoverToolbar;
        if (_isGhostMode) return null;

        _hoverToolbar = CreateHoverToolbar();
        if (_rootGrid != null && !_rootGrid.Children.Contains(_hoverToolbar))
        {
            _rootGrid.Children.Add(_hoverToolbar);
        }

        return _hoverToolbar;
    }

    private Border CreateHoverToolbar()
    {
        var toolbarBorder = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 4, 4, 0),
            CornerRadius = new CornerRadius(6),
            Background = ToolbarBackgroundBrush,
            BorderBrush = ToolbarBorderBrush,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(3, 2, 3, 2),
            Opacity = 0.0
        };
        Panel.SetZIndex(toolbarBorder, 9999);

        var stack = new StackPanel { Orientation = Orientation.Horizontal };

        // 1. Nút Lock / Pin Position
        string lockIcon = _isPositionLocked ? "🔒" : "🔓";
        var btnLock = CreateToolbarButton(lockIcon, "Khóa / Mở khóa vị trí (Lock Position)", out _lockButtonText);
        btnLock.Click += (_, _) => ToggleLockPosition();
        stack.Children.Add(btnLock);

        // 2. Nút Ghost Mode
        var btnGhost = CreateToolbarButton("👻", "Chế độ Ghost Mode - Click-Through (Ctrl+Alt+W)", out _);
        btnGhost.Click += (_, _) => ToggleGhostMode();
        stack.Children.Add(btnGhost);

        // 3. Nút Theme / Opacity Cycle
        var btnTheme = CreateToolbarButton("🎨", "Đổi giao diện Theme (Fluent / Mono / Pixel / Neon)", out _);
        btnTheme.Click += (_, _) => CycleTheme();
        stack.Children.Add(btnTheme);

        toolbarBorder.Child = stack;
        return toolbarBorder;
    }

    private Button CreateToolbarButton(string icon, string tooltip, out TextBlock textBlock)
    {
        textBlock = new TextBlock
        {
            Text = icon,
            FontSize = 11,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        var btn = new Button
        {
            Content = textBlock,
            Width = 24,
            Height = 20,
            Margin = new Thickness(1, 0, 1, 0),
            Background = ToolbarButtonBackgroundBrush,
            BorderThickness = new Thickness(0),
            Foreground = ToolbarButtonForegroundBrush,
            Cursor = Cursors.Hand,
            ToolTip = tooltip,
            Focusable = false
        };

        return btn;
    }

    protected override void OnContentChanged(object oldContent, object newContent)
    {
        if (!_isWrappingContent && newContent != null && newContent != _rootGrid)
        {
            _isWrappingContent = true;
            if (_contentPresenter != null)
            {
                _contentPresenter.Content = newContent;
            }
            Content = _rootGrid;
            _isWrappingContent = false;
            return;
        }

        base.OnContentChanged(oldContent, newContent);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        var helper = new WindowInteropHelper(this);
        _hwnd = helper.Handle;

        if (_hwnd != IntPtr.Zero)
        {
            // 1. Borderless hoàn toàn (Tắt caption, thickframe, minimize, maximize)
            _windowService.ConfigureBorderless(_hwnd);

            // 2. Ẩn khỏi Taskbar & Alt+Tab bằng Extended Style WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE
            _windowService.ConfigureAsToolWindow(_hwnd);

            // 3. Neo vào tầng nền Desktop (Progman) chống che lấp app khác và miễn nhiễm Win + D
            _windowService.AttachToDesktop(_hwnd);

            // 4. Bo góc phần cứng GPU Windows 11 bằng DWM
            bool isSmall = SizeCategory == WidgetSize.Small;
            _windowService.SetHardwareRoundedCorners(_hwnd, isSmall);

            // 5. Giữ hiệu ứng kính mờ (Acrylic) sáng đẹp
            ApplyCurrentThemeBackdrop();

            // 6. Hook WndProc
            var source = HwndSource.FromHwnd(_hwnd);
            source?.AddHook(HwndMessageHook);

            // 7. Đăng ký phím tắt Ctrl + Alt + W vào cửa sổ này
            _shortcutService.RegisterShortcuts(_hwnd);

            // 8. Khôi phục vị trí đã lưu
            RestoreSavedLayout();

            // 9. Đảm bảo cấu hình vị trí ban đầu được lưu lại nếu là lần mở đầu tiên
            SaveCurrentLayout();
        }
    }

    private void ApplyCurrentThemeBackdrop()
    {
        if (_hwnd == IntPtr.Zero) return;

        var colors = _themeManager.GetCurrentColors();
        Color tint = Color.FromArgb(
            (byte)(colors.BackgroundOpacity * 255),
            colors.BackgroundTint.R,
            colors.BackgroundTint.G,
            colors.BackgroundTint.B
        );

        bool isSmall = SizeCategory == WidgetSize.Small;
        GlassInterop.EnableAcrylic(_hwnd, tint, isDark: true, isSmallCorner: isSmall);

        if (_shellBorder != null)
        {
            _shellBorder.BorderBrush = FrozenSolidColorBrushPool.GetBrush(
                colors.BorderColor.A,
                colors.BorderColor.R,
                colors.BorderColor.G,
                colors.BorderColor.B
            );
            _shellBorder.BorderThickness = new Thickness(colors.BorderThicknessDip);
            _shellBorder.CornerRadius = new CornerRadius(colors.CornerRadiusDip);
        }

        if (_pulseBorder != null)
        {
            _pulseBorder.CornerRadius = new CornerRadius(colors.CornerRadiusDip);
        }
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        ApplyCurrentThemeBackdrop();
    }

    private void RestoreSavedLayout()
    {
        var saved = _storageService.GetLayout(WidgetId);
        if (saved != null)
        {
            Left = saved.LeftDip;
            Top = saved.TopDip;
            if (saved.IsGhostMode)
            {
                SetGhostMode(true, triggerPulse: false);
            }
        }
        else
        {
            // Only apply default fallback if Left and Top were not already pre-set before window show
            if (double.IsNaN(Left) || (Left == 0 && Top == 0))
            {
                Left = 60;
                Top = 60;
            }
        }
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        if (!_isGhostMode)
        {
            var toolbar = EnsureHoverToolbar();
            toolbar?.BeginAnimation(UIElement.OpacityProperty, FrozenHoverEnterAnimation);
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverToolbar != null)
        {
            _hoverToolbar.BeginAnimation(UIElement.OpacityProperty, FrozenHoverLeaveAnimation);
        }
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_isGhostMode || _isPositionLocked) return;

        // Nếu click vào thanh Toolbar hoặc các control tương tác (Button, Slider...) thì không kích hoạt kéo thả cửa sổ
        if (e.OriginalSource is DependencyObject dep)
        {
            if (IsDescendantOf(dep, _hoverToolbar)) return;
            if (IsInteractiveControl(dep)) return;
        }

        if (e.LeftButton == MouseButtonState.Pressed && _hwnd != IntPtr.Zero)
        {
            // Bắt đầu kéo thả siêu mượt 120Hz/144Hz bằng Native Win32
            _windowService.StartNativeDrag(_hwnd);
        }
    }

    private static bool IsInteractiveControl(DependencyObject dep)
    {
        DependencyObject? current = dep;
        while (current != null)
        {
            if (current is System.Windows.Controls.Primitives.ButtonBase ||
                current is System.Windows.Controls.TextBox ||
                current is System.Windows.Controls.Primitives.ScrollBar ||
                current is System.Windows.Controls.Slider ||
                current is System.Windows.Controls.ComboBox)
            {
                return true;
            }
            current = VisualTreeHelper.GetParent(current);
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
            current = VisualTreeHelper.GetParent(current);
        }
        return false;
    }

    public void SetPosition(double left, double top)
    {
        Left = left;
        Top = top;

        if (_hwnd != IntPtr.Zero)
        {
            double dpiScale = _windowService.GetDpiScale(_hwnd);
            int pixelX = (int)Math.Round(left * dpiScale);
            int pixelY = (int)Math.Round(top * dpiScale);
            SetWindowPos(_hwnd, IntPtr.Zero, pixelX, pixelY, 0, 0,
                Win32Constants.SWP_NOSIZE | Win32Constants.SWP_NOZORDER | Win32Constants.SWP_NOACTIVATE);
        }

        SaveCurrentLayout();
    }

    public void ToggleLockPosition()
    {
        SetLockPosition(!_isPositionLocked);
    }

    public void SetLockPosition(bool locked)
    {
        _isPositionLocked = locked;
        if (_lockButtonText != null)
        {
            _lockButtonText.Text = _isPositionLocked ? "🔒" : "🔓";
        }
        LockPositionChanged?.Invoke(this, _isPositionLocked);
    }

    public void ToggleGhostMode()
    {
        SetGhostMode(!_isGhostMode, triggerPulse: true);
    }

    public void SetGhostMode(bool enable, bool triggerPulse = true)
    {
        _isGhostMode = enable;
        _windowService.SetGhostMode(_hwnd, enable);

        if (_shellBorder != null)
        {
            // Hạ độ mờ viền khi ở Ghost Mode để chìm mượt vào Desktop
            _shellBorder.Opacity = _isGhostMode ? 0.35 : 1.0;
        }

        if (_hoverToolbar != null)
        {
            _hoverToolbar.Opacity = 0.0;
        }

        if (triggerPulse)
        {
            TriggerPulseBorderAnimation();
        }

        GhostModeChanged?.Invoke(this, _isGhostMode);
        SaveCurrentLayout();
    }

    public void CycleTheme()
    {
        int next = ((int)_themeManager.CurrentTheme + 1) % 4;
        _themeManager.CurrentTheme = (ThemeType)next;
    }

    public void TriggerPulseBorderAnimation()
    {
        var border = EnsurePulseBorder();
        border.BeginAnimation(UIElement.OpacityProperty, FrozenPulseAnimation);
    }

    public void SaveCurrentLayout()
    {
        double currentLeft = Left;
        double currentTop = Top;

        if (_hwnd != IntPtr.Zero && GetWindowRect(_hwnd, out RECT rect))
        {
            double dpiScale = _windowService.GetDpiScale(_hwnd);
            currentLeft = rect.Left / dpiScale;
            currentTop = rect.Top / dpiScale;
            Left = currentLeft;
            Top = currentTop;
        }

        string monitorDevice = _windowService.GetMonitorDeviceName(_hwnd);

        _storageService.SaveLayout(new WidgetLayoutConfig(
            WidgetId: WidgetId,
            LeftDip: currentLeft,
            TopDip: currentTop,
            WidthDip: Width,
            HeightDip: Height,
            MonitorDeviceName: monitorDevice,
            IsGhostMode: _isGhostMode,
            IsVisible: Visibility == Visibility.Visible
        ));
    }

    private IntPtr HwndMessageHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            // 1. Chống thu nhỏ khi bấm Win + D (Desktop Pinning)
            case Win32Constants.WM_WINDOWPOSCHANGING:
            {
                if (lParam != IntPtr.Zero)
                {
                    var pos = Marshal.PtrToStructure<WINDOWPOS>(lParam);
                    if ((pos.flags & Win32Constants.SWP_HIDEWINDOW) != 0)
                    {
                        pos.flags &= ~Win32Constants.SWP_HIDEWINDOW;
                        pos.flags |= Win32Constants.SWP_SHOWWINDOW;
                        pos.flags |= Win32Constants.SWP_NOZORDER;
                        Marshal.StructureToPtr(pos, lParam, false);
                    }
                }
                break;
            }

            // 2. Chặn hoàn toàn lệnh Minimize từ hệ thống
            case Win32Constants.WM_SYSCOMMAND:
            {
                if ((wParam.ToInt64() & 0xFFF0) == Win32Constants.SC_MINIMIZE)
                {
                    handled = true;
                    return IntPtr.Zero;
                }
                break;
            }

            // 3. Giữ kính mờ Acrylic luôn sáng rực, không chuyển xám đục khi mất focus
            case Win32Constants.WM_NCACTIVATE:
            {
                handled = true;
                return DefWindowProc(hwnd, Win32Constants.WM_NCACTIVATE, (IntPtr)1, lParam);
            }

            // 4. Kéo thả siêu mượt kết hợp Smart Snapping trong lúc nhận WM_MOVING
            case Win32Constants.WM_MOVING:
            {
                if (!_isPositionLocked && lParam != IntPtr.Zero)
                {
                    var rect = Marshal.PtrToStructure<RECT>(lParam);
                    double dpiScale = _windowService.GetDpiScale(hwnd);

                    double xDip = rect.Left / dpiScale;
                    double yDip = rect.Top / dpiScale;
                    double wDip = (rect.Right - rect.Left) / dpiScale;
                    double hDip = (rect.Bottom - rect.Top) / dpiScale;

                    var bounds = _windowService.GetMonitorWorkAreaBoundsDip(hwnd);
                    var otherPositions = _otherWidgetsProvider?.Invoke() ?? Enumerable.Empty<WidgetPosition>();

                    var snapped = _snappingEngine.CalculateSnappedPosition(
                        currentXDip: xDip,
                        currentYDip: yDip,
                        widthDip: wDip,
                        heightDip: hDip,
                        otherWidgets: otherPositions,
                        screenWidthDip: bounds.WidthDip,
                        screenHeightDip: bounds.HeightDip,
                        snapThresholdDip: 12.0,
                        workAreaLeftDip: bounds.LeftDip,
                        workAreaTopDip: bounds.TopDip,
                        gridStepDip: 12.0
                    );

                    int newLeft = (int)Math.Round(snapped.XDip * dpiScale);
                    int newTop = (int)Math.Round(snapped.YDip * dpiScale);
                    int newWidth = rect.Right - rect.Left;
                    int newHeight = rect.Bottom - rect.Top;

                    rect.Left = newLeft;
                    rect.Top = newTop;
                    rect.Right = newLeft + newWidth;
                    rect.Bottom = newTop + newHeight;

                    Marshal.StructureToPtr(rect, lParam, false);
                    handled = true;
                    return (IntPtr)1;
                }
                break;
            }

            // 5. Kết thúc di chuyển -> Lưu vị trí và Monitor ID xuống file JSON
            case Win32Constants.WM_EXITSIZEMOVE:
            {
                SaveCurrentLayout();
                handled = true;
                return IntPtr.Zero;
            }

            case Win32Constants.WM_DISPLAYCHANGE:
            {
                Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
                {
                    if (!IsVisible || _hwnd == IntPtr.Zero) return;

                    var bounds = _windowService.GetMonitorWorkAreaBoundsDip(_hwnd);
                    double left = Math.Clamp(Left, bounds.LeftDip,
                        bounds.LeftDip + Math.Max(0, bounds.WidthDip - Width));
                    double top = Math.Clamp(Top, bounds.TopDip,
                        bounds.TopDip + Math.Max(0, bounds.HeightDip - Height));
                    if (left != Left || top != Top)
                    {
                        Left = left;
                        Top = top;
                        SaveCurrentLayout();
                    }
                }));
                break;
            }

            // 6. Xử lý Hotkey toàn cục
            case Win32Constants.WM_HOTKEY:
            {
                if (_shortcutService is GlobalShortcutService svc)
                {
                    svc.HandleWindowMessage(msg, wParam);
                }
                break;
            }
        }

        return IntPtr.Zero;
    }

    protected override void OnClosed(EventArgs e)
    {
        _shortcutService.UnregisterShortcuts(_hwnd);
        _themeManager.ThemeChanged -= OnThemeChanged;

        // Dừng các animation đang chạy trên các phần tử visual
        if (_hoverToolbar != null)
        {
            _hoverToolbar.BeginAnimation(UIElement.OpacityProperty, null);
        }
        if (_pulseBorder != null)
        {
            _pulseBorder.BeginAnimation(UIElement.OpacityProperty, null);
        }

        // Dọn dẹp View và ViewModel để triệt tiêu memory leak và zombie timers
        if (_contentPresenter?.Content is FrameworkElement fe)
        {
            if (fe.DataContext is IDisposable dc)
            {
                dc.Dispose();
            }
            if (fe is IDisposable d)
            {
                d.Dispose();
            }
            _contentPresenter.Content = null;
        }

        // Giải phóng visual tree references của window
        if (_shellBorder != null)
        {
            _shellBorder.Child = null;
        }
        _rootGrid?.Children.Clear();
        _isWrappingContent = true;
        Content = null;
        _isWrappingContent = false;

        _lockButtonText = null;
        _hoverToolbar = null;
        _pulseBorder = null;
        _contentPresenter = null;
        _shellBorder = null;
        _rootGrid = null;

        if (_hwnd != IntPtr.Zero)
        {
            GlassInterop.ReleaseWindow(_hwnd);
        }

        base.OnClosed(e);
    }
}
