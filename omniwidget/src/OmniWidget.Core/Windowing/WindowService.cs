using System.Runtime.InteropServices;

namespace OmniWidget.Core.Windowing;

public interface IWindowService
{
    void ConfigureAsToolWindow(IntPtr hwnd);
    void ConfigureBorderless(IntPtr hwnd);
    void SetHardwareRoundedCorners(IntPtr hwnd, bool isSmall);
    void SetSystemBackdrop(IntPtr hwnd, int backdropType, bool isDark);
    void SetGhostMode(IntPtr hwnd, bool isGhostModeEnabled);
    bool IsGhostMode(IntPtr hwnd);
    void PinToDesktopBottom(IntPtr hwnd);
    void AttachToDesktop(IntPtr hwnd);
    void AttachToDesktopWorkerW(IntPtr hwnd);
    void StartNativeDrag(IntPtr hwnd);
    double GetDpiScale(IntPtr hwnd);
    string GetMonitorDeviceName(IntPtr hwnd);
    (double WidthDip, double HeightDip) GetMonitorWorkAreaDip(IntPtr hwnd);
    (double LeftDip, double TopDip, double WidthDip, double HeightDip) GetMonitorWorkAreaBoundsDip(IntPtr hwnd);
}

public class WindowService : IWindowService
{
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

    public static IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex)
    {
        if (IntPtr.Size == 8)
            return GetWindowLongPtr64(hWnd, nIndex);
        return new IntPtr(GetWindowLong32(hWnd, nIndex));
    }

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

    public static IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong)
    {
        if (IntPtr.Size == 8)
            return SetWindowLongPtr64(hWnd, nIndex, dwNewLong);
        return new IntPtr(SetWindowLong32(hWnd, nIndex, dwNewLong.ToInt32()));
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr FindWindow(string lpClassName, string? lpWindowName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr FindWindowEx(IntPtr parentHandle, IntPtr childAfter, string className, string? windowTitle);

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX lpmi);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS pMarInset);

    /// <summary>
    /// Cấu hình cờ WS_EX_TOOLWINDOW (ẩn khỏi Alt+Tab/Taskbar) và WS_EX_NOACTIVATE
    /// </summary>
    public void ConfigureAsToolWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;

        long exStyle = GetWindowLongPtr(hwnd, Win32Constants.GWL_EXSTYLE).ToInt64();
        exStyle |= Win32Constants.WS_EX_TOOLWINDOW;
        exStyle |= Win32Constants.WS_EX_NOACTIVATE;
        exStyle &= ~Win32Constants.WS_EX_APPWINDOW;

        SetWindowLongPtr(hwnd, Win32Constants.GWL_EXSTYLE, new IntPtr(exStyle));

        SetWindowPos(
            hwnd,
            IntPtr.Zero,
            0, 0, 0, 0,
            Win32Constants.SWP_NOMOVE | Win32Constants.SWP_NOSIZE | Win32Constants.SWP_NOZORDER |
            Win32Constants.SWP_NOACTIVATE | Win32Constants.SWP_FRAMECHANGED
        );
    }

    /// <summary>
    /// Gỡ bỏ hoàn toàn viền cửa sổ, nút phóng to, thu nhỏ, đóng, thanh tiêu đề
    /// </summary>
    public void ConfigureBorderless(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;

        long style = GetWindowLongPtr(hwnd, Win32Constants.GWL_STYLE).ToInt64();
        style &= ~Win32Constants.WS_CAPTION;
        style &= ~Win32Constants.WS_THICKFRAME;
        style &= ~Win32Constants.WS_MINIMIZEBOX;
        style &= ~Win32Constants.WS_MAXIMIZEBOX;
        style &= ~Win32Constants.WS_SYSMENU;

        SetWindowLongPtr(hwnd, Win32Constants.GWL_STYLE, new IntPtr(style));

        SetWindowPos(
            hwnd,
            IntPtr.Zero,
            0, 0, 0, 0,
            Win32Constants.SWP_NOMOVE | Win32Constants.SWP_NOSIZE | Win32Constants.SWP_NOZORDER |
            Win32Constants.SWP_NOACTIVATE | Win32Constants.SWP_FRAMECHANGED
        );
    }

    /// <summary>
    /// Bo góc phần cứng GPU thông qua DwmSetWindowAttribute
    /// DWMWCP_ROUND (8-12 DIPs) cho Medium/Large, DWMWCP_ROUNDSMALL (4-8 DIPs) cho Small
    /// Đồng thời kích hoạt bóng đổ phần cứng (Drop Shadow)
    /// </summary>
    public void SetHardwareRoundedCorners(IntPtr hwnd, bool isSmall)
    {
        if (hwnd == IntPtr.Zero) return;

        int cornerPreference = isSmall 
            ? Win32Constants.DWMWCP_ROUNDSMALL 
            : Win32Constants.DWMWCP_ROUND;

        DwmSetWindowAttribute(hwnd, Win32Constants.DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPreference, sizeof(int));

        int darkMode = 1;
        DwmSetWindowAttribute(hwnd, Win32Constants.DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));

        // Mở rộng frame margins -1 để DWM vẽ drop shadow tự nhiên trên toàn bộ các cạnh
        var margins = new MARGINS { cxLeftWidth = -1, cxRightWidth = -1, cyTopHeight = -1, cyBottomHeight = -1 };
        DwmExtendFrameIntoClientArea(hwnd, ref margins);
    }

    /// <summary>
    /// Thiết lập chất liệu nền kính mờ Windows 11 (Acrylic / Mica)
    /// </summary>
    public void SetSystemBackdrop(IntPtr hwnd, int backdropType, bool isDark)
    {
        if (hwnd == IntPtr.Zero) return;

        int dark = isDark ? 1 : 0;
        DwmSetWindowAttribute(hwnd, Win32Constants.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));

        if (Environment.OSVersion.Version.Build >= 22621)
        {
            DwmSetWindowAttribute(hwnd, Win32Constants.DWMWA_SYSTEMBACKDROP_TYPE, ref backdropType, sizeof(int));
        }
    }

    /// <summary>
    /// Bắt đầu kéo thả cửa sổ siêu mượt bằng vòng lặp Native Win32 (120Hz/144Hz)
    /// </summary>
    public void StartNativeDrag(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;

        ReleaseCapture();
        SendMessage(hwnd, Win32Constants.WM_NCLBUTTONDOWN, (IntPtr)Win32Constants.HTCAPTION, IntPtr.Zero);
    }

    /// <summary>
    /// Lấy DPI Scale thực tế của màn hình chứa cửa sổ
    /// </summary>
    public double GetDpiScale(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return 1.0;

        try
        {
            uint dpi = GetDpiForWindow(hwnd);
            return dpi > 0 ? dpi / 96.0 : 1.0;
        }
        catch
        {
            return 1.0;
        }
    }

    /// <summary>
    /// Lấy tên Device của màn hình (ví dụ: \\.\DISPLAY1)
    /// </summary>
    public string GetMonitorDeviceName(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return "PrimaryMonitor";

        try
        {
            IntPtr hMonitor = MonitorFromWindow(hwnd, Win32Constants.MONITOR_DEFAULTTONEAREST);
            if (hMonitor != IntPtr.Zero)
            {
                var mi = new MONITORINFOEX();
                mi.cbSize = Marshal.SizeOf<MONITORINFOEX>();
                if (GetMonitorInfo(hMonitor, ref mi))
                {
                    return string.IsNullOrWhiteSpace(mi.szDevice) ? "PrimaryMonitor" : mi.szDevice;
                }
            }
        }
        catch { }

        return "PrimaryMonitor";
    }

    /// <summary>
    /// Lấy kích thước WorkArea của màn hình hiện tại theo DIPs
    /// </summary>
    public (double WidthDip, double HeightDip) GetMonitorWorkAreaDip(IntPtr hwnd)
    {
        var bounds = GetMonitorWorkAreaBoundsDip(hwnd);
        return (bounds.WidthDip, bounds.HeightDip);
    }

    /// <summary>
    /// Lấy toàn bộ tọa độ và kích thước WorkArea của màn hình chứa cửa sổ theo DIPs
    /// </summary>
    public (double LeftDip, double TopDip, double WidthDip, double HeightDip) GetMonitorWorkAreaBoundsDip(IntPtr hwnd)
    {
        double dpiScale = GetDpiScale(hwnd);
        if (hwnd == IntPtr.Zero) return (0, 0, 1920 / dpiScale, 1080 / dpiScale);

        try
        {
            IntPtr hMonitor = MonitorFromWindow(hwnd, Win32Constants.MONITOR_DEFAULTTONEAREST);
            if (hMonitor != IntPtr.Zero)
            {
                var mi = new MONITORINFOEX();
                mi.cbSize = Marshal.SizeOf<MONITORINFOEX>();
                if (GetMonitorInfo(hMonitor, ref mi))
                {
                    double leftDip = mi.rcWork.Left / dpiScale;
                    double topDip = mi.rcWork.Top / dpiScale;
                    double wDip = (mi.rcWork.Right - mi.rcWork.Left) / dpiScale;
                    double hDip = (mi.rcWork.Bottom - mi.rcWork.Top) / dpiScale;
                    return (leftDip, topDip, wDip, hDip);
                }
            }
        }
        catch { }

        return (0, 0, 1920 / dpiScale, 1080 / dpiScale);
    }

    /// <summary>
    /// Neo widget vào tầng Desktop (Progman / WorkerW) để miễn nhiễm hoàn toàn với Win + D
    /// và không che lấp các ứng dụng đang làm việc khác
    /// </summary>
    public void AttachToDesktop(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;

        IntPtr progman = FindWindow("Progman", null);
        if (progman != IntPtr.Zero)
        {
            SetWindowLongPtr(hwnd, Win32Constants.GWLP_HWNDPARENT, progman);
        }
        else
        {
            PinToDesktopBottom(hwnd);
        }
    }

    /// <summary>
    /// Ghim cửa sổ xuống tầng đáy Desktop (HWND_BOTTOM)
    /// </summary>
    public void PinToDesktopBottom(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;

        SetWindowPos(
            hwnd, 
            Win32Constants.HWND_BOTTOM, 
            0, 0, 0, 0, 
            Win32Constants.SWP_NOMOVE | Win32Constants.SWP_NOSIZE | Win32Constants.SWP_NOACTIVATE | Win32Constants.SWP_SHOWWINDOW
        );
    }

    /// <summary>
    /// Tìm cửa sổ WorkerW của Desktop đằng sau SHELLDLL_DefView để neo widget trực tiếp vào Desktop
    /// </summary>
    public void AttachToDesktopWorkerW(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;

        IntPtr workerW = IntPtr.Zero;
        IntPtr progman = FindWindow("Progman", null);

        EnumWindows((topHandle, _) =>
        {
            IntPtr shellView = FindWindowEx(topHandle, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (shellView != IntPtr.Zero)
            {
                workerW = FindWindowEx(IntPtr.Zero, topHandle, "WorkerW", null);
                return false;
            }
            return true;
        }, IntPtr.Zero);

        if (workerW != IntPtr.Zero)
        {
            SetParent(hwnd, workerW);
        }
        else if (progman != IntPtr.Zero)
        {
            SetParent(hwnd, progman);
        }
        else
        {
            PinToDesktopBottom(hwnd);
        }
    }

    /// <summary>
    /// Kích hoạt hoặc hủy chế độ xuyên thấu chuột (Ghost Mode)
    /// </summary>
    public void SetGhostMode(IntPtr hwnd, bool isGhostModeEnabled)
    {
        if (hwnd == IntPtr.Zero) return;

        long exStyle = GetWindowLongPtr(hwnd, Win32Constants.GWL_EXSTYLE).ToInt64();

        if (isGhostModeEnabled)
        {
            exStyle |= (Win32Constants.WS_EX_TRANSPARENT | Win32Constants.WS_EX_LAYERED);
        }
        else
        {
            exStyle &= ~Win32Constants.WS_EX_TRANSPARENT;
        }

        SetWindowLongPtr(hwnd, Win32Constants.GWL_EXSTYLE, new IntPtr(exStyle));

        SetWindowPos(
            hwnd,
            IntPtr.Zero,
            0, 0, 0, 0,
            Win32Constants.SWP_NOMOVE | Win32Constants.SWP_NOSIZE | Win32Constants.SWP_NOZORDER |
            Win32Constants.SWP_NOACTIVATE | Win32Constants.SWP_FRAMECHANGED
        );
    }

    public bool IsGhostMode(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return false;
        long exStyle = GetWindowLongPtr(hwnd, Win32Constants.GWL_EXSTYLE).ToInt64();
        return (exStyle & Win32Constants.WS_EX_TRANSPARENT) != 0;
    }
}
