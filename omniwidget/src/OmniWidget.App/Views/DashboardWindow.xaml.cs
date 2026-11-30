using System;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using OmniWidget.App.Services;
using OmniWidget.App.ViewModels;

namespace OmniWidget.App.Views;

public partial class DashboardWindow : Window, IDashboardWindow
{
    private DashboardViewModel? _viewModel;

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    private const int SW_SHOW = 5;

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    public DashboardWindow() : this(App.Services.GetRequiredService<DashboardViewModel>())
    {
    }

    public DashboardWindow(DashboardViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    public void BringToForeground()
    {
        var helper = new System.Windows.Interop.WindowInteropHelper(this);
        IntPtr hwnd = helper.EnsureHandle();
        if (hwnd != IntPtr.Zero)
        {
            ShowWindow(hwnd, SW_SHOW);
            SetForegroundWindow(hwnd);
        }
    }

    public void ForceClose()
    {
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);

        var disposable = DataContext as IDisposable ?? _viewModel;
        DataContext = null;
        _viewModel = null;
        disposable?.Dispose();
    }
}
