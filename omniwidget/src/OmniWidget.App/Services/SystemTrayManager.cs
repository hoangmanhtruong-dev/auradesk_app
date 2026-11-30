using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using OmniWidget.UI.Themes;

namespace OmniWidget.App.Services;

public interface ISystemTrayManager : IDisposable
{
    void Initialize(Action showDashboardAction, Action exitAction);
    void UpdateState();
}

public class SystemTrayManager : ISystemTrayManager
{
    private readonly IWidgetWindowManager _windowManager;
    private readonly IStartupService _startupService;
    private readonly IThemeManager? _themeManager;

    private NotifyIcon? _notifyIcon;
    private ContextMenuStrip? _contextMenu;
    private ToolStripMenuItem? _startupMenuItem;
    private ToolStripMenuItem? _ghostModeMenuItem;
    private ToolStripMenuItem? _toggleWidgetsMenuItem;

    private Action? _showDashboardAction;
    private Action? _exitAction;
    private bool _isDisposed;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public SystemTrayManager(
        IWidgetWindowManager windowManager,
        IStartupService startupService,
        IThemeManager? themeManager = null)
    {
        _windowManager = windowManager;
        _startupService = startupService;
        _themeManager = themeManager;
    }

    public void Initialize(Action showDashboardAction, Action exitAction)
    {
        _showDashboardAction = showDashboardAction;
        _exitAction = exitAction;

        _contextMenu = new ContextMenuStrip();
        _contextMenu.RenderMode = ToolStripRenderMode.System;

        // 1. Tiêu đề ứng dụng
        var titleItem = new ToolStripMenuItem("✦ OmniWidget (Windows 11)")
        {
            Enabled = false,
            Font = new Font("Segoe UI", 9, FontStyle.Bold)
        };
        _contextMenu.Items.Add(titleItem);
        _contextMenu.Items.Add(new ToolStripSeparator());

        // 2. Mở Dashboard
        var openItem = new ToolStripMenuItem("Mở Dashboard", null, (_, _) => _showDashboardAction?.Invoke())
        {
            Font = new Font("Segoe UI", 9, FontStyle.Bold)
        };
        _contextMenu.Items.Add(openItem);

        // 3. Bật/Tắt Ghost Mode (Ctrl + Alt + W)
        _ghostModeMenuItem = new ToolStripMenuItem("Bật/Tắt Ghost Mode (Ctrl+Alt+W)", null, (_, _) =>
        {
            _windowManager.ToggleAllGhostMode();
            UpdateState();
        });
        _contextMenu.Items.Add(_ghostModeMenuItem);

        // 4. Ẩn / Hiện nhanh toàn bộ Widget
        _toggleWidgetsMenuItem = new ToolStripMenuItem("Ẩn/Hiện nhanh toàn bộ Widget", null, (_, _) =>
        {
            _windowManager.ToggleAllWidgets();
            UpdateState();
        });
        _contextMenu.Items.Add(_toggleWidgetsMenuItem);

        _contextMenu.Items.Add(new ToolStripSeparator());

        // 5. Khởi động cùng Windows
        _startupMenuItem = new ToolStripMenuItem("Khởi động cùng Windows", null, (_, _) =>
        {
            bool currentState = _startupService.IsRunAtStartupEnabled();
            _startupService.SetRunAtStartup(!currentState);
            UpdateState();
        });
        _contextMenu.Items.Add(_startupMenuItem);

        _contextMenu.Items.Add(new ToolStripSeparator());

        // 6. Thoát hoàn toàn
        var exitItem = new ToolStripMenuItem("Thoát hoàn toàn", null, (_, _) => _exitAction?.Invoke());
        _contextMenu.Items.Add(exitItem);

        // Tạo Icon đại diện trên khay hệ thống
        Icon trayIcon = CreateDefaultTrayIcon();

        _contextMenu.Opening += (_, _) => UpdateState();

        _notifyIcon = new NotifyIcon
        {
            Icon = trayIcon,
            Text = "OmniWidget - Windows 11 Desktop Widgets",
            ContextMenuStrip = _contextMenu,
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => _showDashboardAction?.Invoke();
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                _showDashboardAction?.Invoke();
            }
        };

        UpdateState();
    }

    public void UpdateState()
    {
        if (_startupMenuItem != null)
        {
            _startupMenuItem.Checked = _startupService.IsRunAtStartupEnabled();
        }

        if (_ghostModeMenuItem != null)
        {
            var openIds = _windowManager.GetOpenWidgetIds();
            bool anyGhost = openIds.Count > 0 && openIds.Any(id => _windowManager.IsGhostMode(id));
            _ghostModeMenuItem.Checked = anyGhost;
        }

        if (_toggleWidgetsMenuItem != null)
        {
            bool anyOpen = _windowManager.AreAnyWidgetsOpen();
            _toggleWidgetsMenuItem.Text = anyOpen 
                ? "Ẩn toàn bộ Widget ngoài Desktop" 
                : "Hiện lại toàn bộ Widget";
        }
    }

    private static Icon CreateDefaultTrayIcon()
    {
        try
        {
            using var bitmap = new Bitmap(32, 32);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                // Nền bo tròn xanh Windows 11 Fluent
                using var bgBrush = new SolidBrush(Color.FromArgb(0, 120, 215));
                g.FillEllipse(bgBrush, 2, 2, 28, 28);

                // Viền sáng
                using var pen = new Pen(Color.FromArgb(100, 255, 255, 255), 1.5f);
                g.DrawEllipse(pen, 2, 2, 28, 28);

                // Ký tự "W" ở trung tâm
                using var font = new Font("Segoe UI", 13, FontStyle.Bold);
                using var textBrush = new SolidBrush(Color.White);
                var stringFormat = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                };
                g.DrawString("W", font, textBrush, new RectangleF(0, 1, 32, 32), stringFormat);
            }

            IntPtr hIcon = bitmap.GetHicon();
            try
            {
                using var rawIcon = Icon.FromHandle(hIcon);
                return (Icon)rawIcon.Clone();
            }
            finally
            {
                DestroyIcon(hIcon);
            }
        }
        catch
        {
            return SystemIcons.Application;
        }
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        if (_notifyIcon != null)
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _notifyIcon = null;
        }

        if (_contextMenu != null)
        {
            _contextMenu.Dispose();
            _contextMenu = null;
        }
    }
}
