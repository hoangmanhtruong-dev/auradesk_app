using System;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using OmniWidget.App.Views;
using Application = System.Windows.Application;

namespace OmniWidget.App.Services;

public interface IDashboardWindow
{
    WindowState WindowState { get; set; }
    void Show();
    bool Activate();
    void Close();
    void BringToForeground();
    event EventHandler? Closed;
}

public interface IDashboardCoordinator
{
    bool IsDashboardOpen { get; }
    IDashboardWindow? CurrentWindow { get; }
    void ShowOrActivateDashboard();
    void CloseDashboard();
}

public class DashboardCoordinator : IDashboardCoordinator
{
    private readonly Func<IDashboardWindow> _windowFactory;
    private readonly Action<IDashboardWindow?>? _setMainWindow;
    private IDashboardWindow? _currentWindow;
    private bool _isOpening;

    public DashboardCoordinator(IServiceProvider services)
        : this(() => services.GetRequiredService<DashboardWindow>(),
               win =>
               {
                   if (Application.Current != null)
                   {
                       Application.Current.MainWindow = win as Window;
                   }
               })
    {
    }

    public DashboardCoordinator(Func<IDashboardWindow> windowFactory, Action<IDashboardWindow?>? setMainWindow = null)
    {
        _windowFactory = windowFactory ?? throw new ArgumentNullException(nameof(windowFactory));
        _setMainWindow = setMainWindow;
    }

    public bool IsDashboardOpen => _currentWindow != null;

    public IDashboardWindow? CurrentWindow => _currentWindow;

    public void ShowOrActivateDashboard()
    {
        if (Application.Current?.Dispatcher != null && !Application.Current.Dispatcher.CheckAccess())
        {
            Application.Current.Dispatcher.Invoke(ShowOrActivateDashboard);
            return;
        }

        if (_isOpening) return;
        _isOpening = true;

        try
        {
            if (_currentWindow != null)
            {
                if (_currentWindow.WindowState == WindowState.Minimized)
                {
                    _currentWindow.WindowState = WindowState.Normal;
                }
                _currentWindow.Show();
                _currentWindow.Activate();
                _currentWindow.BringToForeground();
                return;
            }

            var window = _windowFactory();
            _currentWindow = window;
            _setMainWindow?.Invoke(window);

            window.Closed += OnWindowClosed;

            if (window is Window w)
            {
                RoutedEventHandler? onLoaded = null;
                onLoaded = (_, _) =>
                {
                    w.Loaded -= onLoaded;
                    Console.WriteLine($"[OmniWidget] Dashboard đã tải lên giao diện ({w.ActualWidth}x{w.ActualHeight}).");
                };
                w.Loaded += onLoaded;
            }

            window.Show();
            window.Activate();
            window.BringToForeground();
        }
        finally
        {
            _isOpening = false;
        }
    }

    public void CloseDashboard()
    {
        if (Application.Current?.Dispatcher != null && !Application.Current.Dispatcher.CheckAccess())
        {
            Application.Current.Dispatcher.Invoke(CloseDashboard);
            return;
        }

        if (_currentWindow != null)
        {
            var win = _currentWindow;
            _currentWindow = null;
            win.Closed -= OnWindowClosed;
            _setMainWindow?.Invoke(null);
            win.Close();

            TriggerMemoryCleanup();
        }
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        if (sender is IDashboardWindow win)
        {
            win.Closed -= OnWindowClosed;
        }

        if (ReferenceEquals(_currentWindow, sender))
        {
            _currentWindow = null;
        }

        _setMainWindow?.Invoke(null);

        TriggerMemoryCleanup();
    }

    private static void TriggerMemoryCleanup()
    {
        GC.Collect(2, GCCollectionMode.Aggressive);
        GC.WaitForPendingFinalizers();
        GC.Collect(2, GCCollectionMode.Aggressive);
    }
}
