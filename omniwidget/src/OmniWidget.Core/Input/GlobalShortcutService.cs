using System.Runtime.InteropServices;
using OmniWidget.Core.Windowing;

namespace OmniWidget.Core.Input;

public interface IGlobalShortcutService : IDisposable
{
    event EventHandler? GhostModeToggleRequested;
    bool RegisterShortcuts(IntPtr windowHandle);
    void UnregisterShortcuts(IntPtr windowHandle);
    void UnregisterShortcuts();
    void TriggerGhostModeToggle();
}

public class GlobalShortcutService : IGlobalShortcutService
{
    private const int HOTKEY_ID_GHOST_MODE = 9001;
    private IntPtr _windowHandle = IntPtr.Zero;

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    public event EventHandler? GhostModeToggleRequested;

    /// <summary>
    /// Đăng ký tổ hợp phím toàn cục: Ctrl + Alt + W để bật/tắt Ghost Mode
    /// </summary>
    public bool RegisterShortcuts(IntPtr windowHandle)
    {
        if (windowHandle == IntPtr.Zero) return false;

        // Nếu đã được đăng ký thành công trên một cửa sổ còn sống thì giữ nguyên
        if (_windowHandle != IntPtr.Zero && IsWindow(_windowHandle))
        {
            return true;
        }

        _windowHandle = windowHandle;
        const uint VK_W = 0x57;
        uint modifiers = Win32Constants.MOD_CONTROL | Win32Constants.MOD_ALT | Win32Constants.MOD_NOREPEAT;

        return RegisterHotKey(_windowHandle, HOTKEY_ID_GHOST_MODE, modifiers, VK_W);
    }

    public void HandleWindowMessage(int msg, IntPtr wParam)
    {
        if (msg == Win32Constants.WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID_GHOST_MODE)
        {
            TriggerGhostModeToggle();
        }
    }

    public void TriggerGhostModeToggle()
    {
        GhostModeToggleRequested?.Invoke(this, EventArgs.Empty);
    }

    public void UnregisterShortcuts(IntPtr windowHandle)
    {
        if (_windowHandle != IntPtr.Zero && _windowHandle == windowHandle)
        {
            UnregisterHotKey(_windowHandle, HOTKEY_ID_GHOST_MODE);
            _windowHandle = IntPtr.Zero;
        }
    }

    public void UnregisterShortcuts()
    {
        if (_windowHandle != IntPtr.Zero)
        {
            UnregisterHotKey(_windowHandle, HOTKEY_ID_GHOST_MODE);
            _windowHandle = IntPtr.Zero;
        }
    }

    public void Dispose()
    {
        UnregisterShortcuts();
    }
}
