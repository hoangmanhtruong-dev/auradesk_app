using System;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Application = System.Windows.Application;

namespace OmniWidget.App.Services;

/// <summary>
/// Minimal abstraction cho cửa sổ Dynamic Island trên desktop.
/// Cho phép DynamicIslandService điều khiển hiển thị, đóng và theo dõi các sự kiện mà không phụ thuộc trực tiếp vào WPF Window cụ thể trong unit test.
/// </summary>
public interface IDynamicIslandWindow
{
    void Show();
    void Close();
    event EventHandler? Closed;
    event EventHandler? OpenControlCenterRequested;
}

/// <summary>
/// Service quản lý vòng đời và điều phối cửa sổ Dynamic Island (Layer A).
/// </summary>
public interface IDynamicIslandService : IDisposable
{
    bool IsOpen { get; }
    void ShowIsland();
    void CloseIsland();
}

/// <summary>
/// Triển khai IDynamicIslandService quản lý một instance Dynamic Island duy nhất,
/// ngăn chặn trùng lặp / reentrancy, marshal sang UI thread qua Dispatcher,
/// và liên kết yêu cầu mở Control Center tới IDashboardCoordinator.
/// </summary>
public class DynamicIslandService : IDynamicIslandService
{
    private readonly Func<IDynamicIslandWindow> _windowFactory;
    private readonly IDashboardCoordinator _dashboardCoordinator;
    private readonly Dispatcher? _dispatcher;

    private IDynamicIslandWindow? _currentWindow;
    private bool _isOpening;
    private bool _isDisposed;

    /// <summary>
    /// Production constructor: phân giải transient IDynamicIslandWindow từ IServiceProvider.
    /// </summary>
    public DynamicIslandService(IServiceProvider serviceProvider, IDashboardCoordinator dashboardCoordinator)
        : this(
            () => serviceProvider.GetRequiredService<IDynamicIslandWindow>(),
            dashboardCoordinator,
            Application.Current?.Dispatcher)
    {
    }

    /// <summary>
    /// Testable constructor cho phép mock factory, coordinator và dispatcher.
    /// </summary>
    public DynamicIslandService(
        Func<IDynamicIslandWindow> windowFactory,
        IDashboardCoordinator dashboardCoordinator,
        Dispatcher? dispatcher = null)
    {
        _windowFactory = windowFactory ?? throw new ArgumentNullException(nameof(windowFactory));
        _dashboardCoordinator = dashboardCoordinator ?? throw new ArgumentNullException(nameof(dashboardCoordinator));
        _dispatcher = dispatcher;
    }

    public bool IsOpen => _currentWindow != null;

    public void ShowIsland()
    {
        if (_isDisposed) return;

        // Marshal to Dispatcher if needed
        if (_dispatcher != null && !_dispatcher.CheckAccess())
        {
            _dispatcher.Invoke(ShowIsland);
            return;
        }

        if (_isOpening) return;
        _isOpening = true;

        try
        {
            if (_currentWindow != null)
            {
                _currentWindow.Show();
                return;
            }

            var window = _windowFactory() ?? throw new InvalidOperationException("Island window factory returned null.");
            _currentWindow = window;

            window.Closed += OnWindowClosed;
            window.OpenControlCenterRequested += OnOpenControlCenterRequested;

            window.Show();
        }
        finally
        {
            _isOpening = false;
        }
    }

    public void CloseIsland()
    {
        if (_isDisposed) return;

        if (_dispatcher != null && !_dispatcher.CheckAccess())
        {
            _dispatcher.Invoke(CloseIsland);
            return;
        }

        if (_currentWindow != null)
        {
            var win = _currentWindow;
            _currentWindow = null;
            UnsubscribeWindowEvents(win);
            win.Close();
        }
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        if (sender is IDynamicIslandWindow win)
        {
            UnsubscribeWindowEvents(win);
            if (ReferenceEquals(_currentWindow, win))
            {
                _currentWindow = null;
            }
        }
        else if (_currentWindow != null)
        {
            UnsubscribeWindowEvents(_currentWindow);
            _currentWindow = null;
        }
    }

    private void OnOpenControlCenterRequested(object? sender, EventArgs e)
    {
        if (_isDisposed) return;
        _dashboardCoordinator.ShowOrActivateDashboard();
    }

    private void UnsubscribeWindowEvents(IDynamicIslandWindow window)
    {
        window.Closed -= OnWindowClosed;
        window.OpenControlCenterRequested -= OnOpenControlCenterRequested;
    }

    public void Dispose()
    {
        if (_isDisposed) return;

        if (_dispatcher != null && !_dispatcher.CheckAccess())
        {
            _dispatcher.Invoke(Dispose);
            return;
        }

        _isDisposed = true;

        if (_currentWindow != null)
        {
            var win = _currentWindow;
            _currentWindow = null;
            UnsubscribeWindowEvents(win);
            win.Close();
        }

        GC.SuppressFinalize(this);
    }
}
