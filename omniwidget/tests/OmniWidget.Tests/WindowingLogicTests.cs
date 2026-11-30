using OmniWidget.Core.Models;
using OmniWidget.Core.Windowing;
using OmniWidget.UI.Themes;
using Xunit;

namespace OmniWidget.Tests;

public class WindowingLogicTests
{
    [Theory]
    [InlineData(WidgetSize.Small, 80, 80)]
    [InlineData(WidgetSize.Medium, 172, 80)]
    [InlineData(WidgetSize.MediumSquare, 172, 172)]
    [InlineData(WidgetSize.WideBanner, 356, 80)]
    [InlineData(WidgetSize.Large, 356, 172)]
    public void WidgetSizeExtensions_ReturnsCorrectDipDimensions(WidgetSize size, double expectedW, double expectedH)
    {
        var (w, h) = size.GetDimensions();
        Assert.Equal(expectedW, w);
        Assert.Equal(expectedH, h);
    }

    [Fact]
    public void ToolWindowFlags_ContainExpectedExtendedStyles()
    {
        int initialStyle = 0;
        int toolWindowStyle = initialStyle | Win32Constants.WS_EX_TOOLWINDOW | Win32Constants.WS_EX_NOACTIVATE;
        toolWindowStyle &= ~Win32Constants.WS_EX_APPWINDOW;

        Assert.True((toolWindowStyle & Win32Constants.WS_EX_TOOLWINDOW) != 0);
        Assert.True((toolWindowStyle & Win32Constants.WS_EX_NOACTIVATE) != 0);
        Assert.False((toolWindowStyle & Win32Constants.WS_EX_APPWINDOW) != 0);
    }

    [Fact]
    public void GhostModeFlags_TogglesTransparentAndLayeredBits()
    {
        int style = 0;
        // Turn ON ghost mode
        style |= (Win32Constants.WS_EX_TRANSPARENT | Win32Constants.WS_EX_LAYERED);
        Assert.True((style & Win32Constants.WS_EX_TRANSPARENT) != 0);
        Assert.True((style & Win32Constants.WS_EX_LAYERED) != 0);

        // Turn OFF ghost mode
        style &= ~Win32Constants.WS_EX_TRANSPARENT;
        Assert.False((style & Win32Constants.WS_EX_TRANSPARENT) != 0);
        Assert.True((style & Win32Constants.WS_EX_LAYERED) != 0);
    }

    [Fact]
    public void BorderlessStyle_ClearsCaptionAndMinMaxFrames()
    {
        int fullStyle = Win32Constants.WS_CAPTION | Win32Constants.WS_THICKFRAME |
                         Win32Constants.WS_MINIMIZEBOX | Win32Constants.WS_MAXIMIZEBOX |
                         Win32Constants.WS_SYSMENU | 0x10000000; // WS_VISIBLE

        fullStyle &= ~Win32Constants.WS_CAPTION;
        fullStyle &= ~Win32Constants.WS_THICKFRAME;
        fullStyle &= ~Win32Constants.WS_MINIMIZEBOX;
        fullStyle &= ~Win32Constants.WS_MAXIMIZEBOX;
        fullStyle &= ~Win32Constants.WS_SYSMENU;

        Assert.Equal(0, fullStyle & Win32Constants.WS_CAPTION);
        Assert.Equal(0, fullStyle & Win32Constants.WS_THICKFRAME);
        Assert.Equal(0, fullStyle & Win32Constants.WS_MINIMIZEBOX);
        Assert.Equal(0, fullStyle & Win32Constants.WS_MAXIMIZEBOX);
        Assert.Equal(0, fullStyle & Win32Constants.WS_SYSMENU);
        Assert.Equal(0x10000000, fullStyle);
    }

    [Fact]
    public void DwmCornerPreference_ValuesMatchWindows11Specification()
    {
        Assert.Equal(2, Win32Constants.DWMWCP_ROUND);
        Assert.Equal(3, Win32Constants.DWMWCP_ROUNDSMALL);
        Assert.Equal(38, Win32Constants.DWMWA_SYSTEMBACKDROP_TYPE);
        Assert.Equal(3, Win32Constants.DWMSBT_TRANSIENTWINDOW); // Acrylic
    }

    [Fact]
    public void ThemeManager_CyclesThroughAllFourThemes()
    {
        var manager = new ThemeManager();
        Assert.Equal(ThemeType.FluentModern, manager.CurrentTheme);

        var fluentColors = manager.GetCurrentColors();
        Assert.Equal(12.0, fluentColors.CornerRadiusDip);

        manager.CurrentTheme = ThemeType.MinimalistMono;
        var monoColors = manager.GetCurrentColors();
        Assert.Equal(6.0, monoColors.CornerRadiusDip);

        manager.CurrentTheme = ThemeType.RetroPixel;
        var pixelColors = manager.GetCurrentColors();
        Assert.Equal(0.0, pixelColors.CornerRadiusDip);

        manager.CurrentTheme = ThemeType.CyberpunkNeon;
        var neonColors = manager.GetCurrentColors();
        Assert.Equal(4.0, neonColors.CornerRadiusDip);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetDesktopWindow();

    [Fact]
    public void MonitorInfoEx_CheckWindowHandle()
    {
        string? name = null;
        var thread = new System.Threading.Thread(() =>
        {
            var ws = new WindowService();
            var win = new System.Windows.Window();
            var helper = new System.Windows.Interop.WindowInteropHelper(win);
            helper.EnsureHandle();
            IntPtr hwnd = helper.Handle;

            name = ws.GetMonitorDeviceName(hwnd);
        });
        thread.SetApartmentState(System.Threading.ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.NotNull(name);
        Assert.StartsWith(@"\\.\DISPLAY", name);
    }

    [Fact]
    public void DesktopPinning_GwlpParent_ConstantMatchesWin32Spec()
    {
        Assert.Equal(-8, Win32Constants.GWLP_HWNDPARENT);
    }

    [Fact]
    public void WindowService_GetMonitorWorkAreaBoundsDip_ReturnsPositiveBounds()
    {
        var ws = new WindowService();
        IntPtr desktop = GetDesktopWindow();
        var bounds = ws.GetMonitorWorkAreaBoundsDip(desktop);

        Assert.True(bounds.WidthDip > 0);
        Assert.True(bounds.HeightDip > 0);
    }

    [Fact]
    public void GlobalShortcutService_DispatchesGhostModeToggleEvent()
    {
        using var shortcutService = new OmniWidget.Core.Input.GlobalShortcutService();
        bool eventFired = false;
        shortcutService.GhostModeToggleRequested += (_, _) => eventFired = true;

        shortcutService.TriggerGhostModeToggle();
        Assert.True(eventFired);
    }

    [Fact]
    public void BaseWidgetWindow_StateProperties_CanBeInstantiatedAndTrackStateWithoutShowingWindow()
    {
        var thread = new System.Threading.Thread(() =>
        {
            var ws = new WindowService();
            var snapping = new OmniWidget.Core.Snapping.SnappingEngine();
            var storage = new OmniWidget.Core.Storage.WidgetStorageService();
            using var shortcut = new OmniWidget.Core.Input.GlobalShortcutService();
            var theme = new ThemeManager();

            var win = new OmniWidget.UI.Controls.BaseWidgetWindow(
                "test.widget",
                WidgetSize.Medium,
                ws,
                snapping,
                storage,
                shortcut,
                theme);

            Assert.False(win.IsGhostMode);
            Assert.False(win.IsPositionLocked);
            Assert.Equal("test.widget", win.WidgetId);
            Assert.Equal(WidgetSize.Medium, win.SizeCategory);

            bool lockChanged = false;
            win.LockPositionChanged += (_, locked) => lockChanged = locked;
            win.ToggleLockPosition();
            Assert.True(win.IsPositionLocked);
            Assert.True(lockChanged);

            win.SetLockPosition(false);
            Assert.False(win.IsPositionLocked);

            win.Close();
        });
        thread.SetApartmentState(System.Threading.ApartmentState.STA);
        thread.Start();
        thread.Join();
    }
}
