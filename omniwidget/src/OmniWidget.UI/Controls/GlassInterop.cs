using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media;
using OmniWidget.Core.Windowing;

namespace OmniWidget.UI.Controls;

public static class GlassInterop
{
    private const int AccentEnableAcrylicBlurBehind = 4;
    private const int WcaAccentPolicy = 19;

    public static bool IsWindows11 => Environment.OSVersion.Version.Build >= 22000;
    public static bool IsWindows11_22H2 => Environment.OSVersion.Version.Build >= 22621;

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public int AccentState;
        public int AccentFlags;
        public uint GradientColor;
        public int AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowCompositionAttributeData
    {
        public int Attribute;
        public IntPtr Data;
        public int SizeOfData;
    }

    [DllImport("user32.dll")]
    private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS pMarInset);

    public readonly record struct BackdropState(Color Tint, bool IsDark, bool IsSmallCorner)
    {
        public static bool ShouldApply(BackdropState? current, Color tint, bool isDark, bool isSmallCorner)
        {
            if (!current.HasValue) return true;
            var val = current.Value;
            return val.Tint != tint || val.IsDark != isDark || val.IsSmallCorner != isSmallCorner;
        }

        public static BackdropStrategy DetermineStrategy(bool isWin11, bool isWin11_22H2, bool systemBackdropSucceeded)
        {
            if (isWin11_22H2 && systemBackdropSucceeded)
            {
                return BackdropStrategy.SystemDwmBackdrop;
            }
            return BackdropStrategy.AccentPolicyFallback;
        }
    }

    public enum BackdropStrategy
    {
        SystemDwmBackdrop,
        AccentPolicyFallback
    }

    private static readonly ConcurrentDictionary<IntPtr, BackdropState> WindowBackdropCache = new();

    /// <summary>
    /// Returns the number of cached window states currently tracked.
    /// </summary>
    public static int CachedWindowCount => WindowBackdropCache.Count;

    /// <summary>
    /// Checks if a window has cached backdrop settings.
    /// </summary>
    public static bool HasCachedState(IntPtr hwnd) => WindowBackdropCache.ContainsKey(hwnd);

    /// <summary>
    /// Releases cached backdrop state for the given HWND, preventing stale cache or memory retention.
    /// </summary>
    public static void ReleaseWindow(IntPtr hwnd)
    {
        if (hwnd != IntPtr.Zero)
        {
            WindowBackdropCache.TryRemove(hwnd, out _);
        }
    }

    /// <summary>
    /// Kích hoạt hiệu ứng kính mờ Acrylic phần cứng, bo góc GPU và drop shadow tự nhiên
    /// </summary>
    public static bool EnableAcrylic(IntPtr hwnd, Color tint, bool isDark, bool isSmallCorner = false)
    {
        if (hwnd == IntPtr.Zero) return false;

        // Early return if settings are unchanged for this HWND
        if (WindowBackdropCache.TryGetValue(hwnd, out var lastState) &&
            !BackdropState.ShouldApply(lastState, tint, isDark, isSmallCorner))
        {
            return true;
        }

        if (HwndSource.FromHwnd(hwnd) is { CompositionTarget: { } target })
        {
            target.BackgroundColor = Colors.Transparent;
        }

        // 1. Cấu hình bo góc phần cứng Windows 11 bằng GPU (DWMWA_WINDOW_CORNER_PREFERENCE)
        if (IsWindows11)
        {
            int cornerPref = isSmallCorner 
                ? Win32Constants.DWMWCP_ROUNDSMALL 
                : Win32Constants.DWMWCP_ROUND;

            DwmSetWindowAttribute(hwnd, Win32Constants.DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, sizeof(int));

            int darkMode = isDark ? 1 : 0;
            DwmSetWindowAttribute(hwnd, Win32Constants.DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));

            // Giữ hiệu ứng bóng đổ tự nhiên của DWM trên toàn bộ 4 cạnh
            var margins = new MARGINS { cxLeftWidth = -1, cxRightWidth = -1, cyTopHeight = -1, cyBottomHeight = -1 };
            DwmExtendFrameIntoClientArea(hwnd, ref margins);
        }

        bool applied = false;

        // 2. Kích hoạt Acrylic Backdrop qua DwmSetWindowAttribute (Windows 11 22H2+)
        if (IsWindows11_22H2)
        {
            int backdrop = Win32Constants.DWMSBT_TRANSIENTWINDOW; // Acrylic
            int hr = DwmSetWindowAttribute(hwnd, Win32Constants.DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
            if (hr == 0) // S_OK
            {
                applied = true;
            }
        }

        // 3. Fallback AccentPolicy Acrylic BlurBehind when system backdrop is unavailable or failed
        if (!applied)
        {
            var accent = new AccentPolicy
            {
                AccentState = AccentEnableAcrylicBlurBehind,
                AccentFlags = 2, // Đảm bảo làm mờ toàn bộ diện tích không bị mất góc
                GradientColor = (uint)((tint.A << 24) | (tint.B << 16) | (tint.G << 8) | tint.R)
            };

            int size = Marshal.SizeOf<AccentPolicy>();
            IntPtr pointer = Marshal.AllocHGlobal(size);

            try
            {
                Marshal.StructureToPtr(accent, pointer, false);
                var data = new WindowCompositionAttributeData 
                { 
                    Attribute = WcaAccentPolicy, 
                    Data = pointer, 
                    SizeOfData = size 
                };
                applied = SetWindowCompositionAttribute(hwnd, ref data) != 0;
            }
            finally
            {
                Marshal.FreeHGlobal(pointer);
            }
        }

        if (applied)
        {
            WindowBackdropCache[hwnd] = new BackdropState(tint, isDark, isSmallCorner);
        }

        return applied;
    }
}
