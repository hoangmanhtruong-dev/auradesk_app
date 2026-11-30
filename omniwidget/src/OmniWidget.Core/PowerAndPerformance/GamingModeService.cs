using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace OmniWidget.Core.PowerAndPerformance;

public class GamingModeService : IGamingModeService
{
    private const uint MONITOR_DEFAULTTONEAREST = 2;
    private PeriodicTimer? _timer;
    private CancellationTokenSource? _cts;
    private bool _isFullscreen;

    public bool IsFullscreenAppActive => _isFullscreen;
    public event EventHandler<GamingModeEventArgs>? StateChanged;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    public void StartMonitoring()
    {
        if (_cts != null) return;

        _cts = new CancellationTokenSource();
        _timer = new PeriodicTimer(TimeSpan.FromMilliseconds(1000));
        _ = MonitorLoopAsync(_timer, _cts.Token);
    }

    public void StopMonitoring()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        _timer?.Dispose();
        _timer = null;
    }

    private async Task MonitorLoopAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                CheckFullscreenState();
            }
        }
        catch (OperationCanceledException) { }
    }

    private void CheckFullscreenState()
    {
        IntPtr fgHwnd = GetForegroundWindow();
        if (fgHwnd == IntPtr.Zero) return;

        // Bỏ qua cửa sổ hệ thống desktop/taskbar
        var className = new StringBuilder(256);
        GetClassName(fgHwnd, className, className.Capacity);
        string name = className.ToString();
        if (name is "Progman" or "WorkerW" or "Shell_TrayWnd")
        {
            UpdateState(false);
            return;
        }

        if (GetWindowRect(fgHwnd, out RECT appRect))
        {
            IntPtr hMonitor = MonitorFromWindow(fgHwnd, MONITOR_DEFAULTTONEAREST);
            var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };

            if (GetMonitorInfo(hMonitor, ref mi))
            {
                // Kiểm tra xem kích thước app có bao trùm toàn bộ màn hình hay không
                bool isCoveringMonitor =
                    appRect.Left <= mi.rcMonitor.Left &&
                    appRect.Top <= mi.rcMonitor.Top &&
                    appRect.Right >= mi.rcMonitor.Right &&
                    appRect.Bottom >= mi.rcMonitor.Bottom;

                UpdateState(isCoveringMonitor);
            }
        }
    }

    private void UpdateState(bool isFullscreen)
    {
        if (_isFullscreen != isFullscreen)
        {
            _isFullscreen = isFullscreen;
            StateChanged?.Invoke(this, new GamingModeEventArgs(_isFullscreen));
        }
    }

    public void Dispose()
    {
        StopMonitoring();
    }
}
