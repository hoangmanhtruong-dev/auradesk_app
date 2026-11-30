using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using OmniWidget.App.Island.ViewModels;
using OmniWidget.App.Island.Views;
using OmniWidget.App.Services;
using OmniWidget.App.ViewModels;
using OmniWidget.App.Views;
using OmniWidget.Core.Chameleon;
using OmniWidget.Core.Input;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.Core.Snapping;
using OmniWidget.Core.Storage;
using OmniWidget.Core.Windowing;
using OmniWidget.Packs.Base;
using OmniWidget.Packs.Base.ViewModels;
using OmniWidget.Packs.Base.Views;
using OmniWidget.Packs.Productivity.ViewModels;
using OmniWidget.Packs.Productivity.Views;
using OmniWidget.Packs.PCMaster.ViewModels;
using OmniWidget.Packs.PCMaster.Views;
using OmniWidget.Packs.StudyAndLocal.Services;
using OmniWidget.Store.Licensing;
using OmniWidget.Store.Trial;
using OmniWidget.UI.Themes;

namespace OmniWidget.App;

public partial class App : System.Windows.Application
{
    public static IServiceProvider Services { get; private set; } = null!;
    private static readonly string LogFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), 
        "OmniWidget", "app_startup.log");

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int dwProcessId);
    private const int ATTACH_PARENT_PROCESS = -1;

    private static bool _isDisposed;
    private string _logFile = LogFile;

    public App()
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        DispatcherUnhandledException += (s, e) =>
        {
            File.AppendAllText(_logFile, $"[DISPATCHER ERROR] {e.Exception}\n");
            e.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (s, e) =>
        {
            File.AppendAllText(_logFile, $"[APPDOMAIN ERROR] {e.ExceptionObject}\n");
        };
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args is ["--auradesk-widgets", var widgetsLayout])
        {
            StartAuraDeskWidgetHost(widgetsLayout);
            return;
        }

        if (e.Args is ["--auradesk-clock", var layoutPath])
        {
            StartAuraDeskClock(layoutPath);
            return;
        }

        AttachConsole(ATTACH_PARENT_PROCESS);
        Console.WriteLine("\n[OmniWidget] Đang khởi động nền tảng Widget...");

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogFile)!);
            File.WriteAllText(LogFile, $"[STARTUP] App started at {DateTime.Now}\n");

            var services = new ServiceCollection();
            ConfigureServices(services);
            Services = services.BuildServiceProvider();
            File.AppendAllText(LogFile, "[OK] Services configured.\n");

            // 1. Khởi động GamingModeService
            var gamingMode = Services.GetRequiredService<IGamingModeService>();
            gamingMode.StartMonitoring();
            File.AppendAllText(LogFile, "[OK] GamingMode monitoring started.\n");

            // 2. Dashboard Coordinator (Layer B - Control Center trên yêu cầu)
            var dashboardCoordinator = Services.GetRequiredService<IDashboardCoordinator>();

            // 3. Dynamic Island Service (Layer A - Luôn sẵn sàng trên Desktop)
            var dynamicIslandService = Services.GetRequiredService<IDynamicIslandService>();

            // 4. Khởi tạo Khay hệ thống (System Tray Icon)
            var trayManager = Services.GetRequiredService<ISystemTrayManager>();
            trayManager.Initialize(
                showDashboardAction: () => dashboardCoordinator.ShowOrActivateDashboard(),
                exitAction: () =>
                {
                    File.AppendAllText(LogFile, "[INFO] Shutdown requested by user from System Tray.\n");
                    Action safeExit = () =>
                    {
                        dynamicIslandService.CloseIsland();
                        dashboardCoordinator.CloseDashboard();
                        DisposeServices();
                        Shutdown();
                    };

                    if (Current?.Dispatcher != null && !Current.Dispatcher.CheckAccess())
                    {
                        Current.Dispatcher.Invoke(safeExit);
                    }
                    else
                    {
                        safeExit();
                    }
                }
            );
            File.AppendAllText(LogFile, "[OK] System Tray Icon initialized.\n");

            // 5. Hiển thị Dynamic Island (Layer A)
            dynamicIslandService.ShowIsland();
            File.AppendAllText(LogFile, "[OK] DynamicIsland shown as Layer A.\n");

            // 6. KHÔI PHỤC CÁC WIDGET ĐANG HIỂN THỊ (Lazy Restore Visible Widgets On Startup)
            var windowManager = Services.GetRequiredService<IWidgetWindowManager>();
            windowManager.RestoreVisibleWidgetsOnStartup();
            File.AppendAllText(LogFile, "[OK] Triggered RestoreVisibleWidgetsOnStartup for desktop widgets.\n");

            // 7. HIỂN THỊ DASHBOARD QUẢN LÝ (Layer B) ngay khi khởi chạy app để người dùng nhìn thấy và tương tác
            dashboardCoordinator.ShowOrActivateDashboard();
            File.AppendAllText(LogFile, "[OK] Dashboard Window opened on startup.\n");

            Console.WriteLine("[OmniWidget] Khởi động thành công!");
            Console.WriteLine("  -> [🏝 Dynamic Island]: Đang chạy ở vị trí Top-Center (Layer A).");
            Console.WriteLine("  -> [✦ Control Center]: Đóng vai trò Layer B (mở theo yêu cầu từ Island hoặc Khay hệ thống).");
            Console.WriteLine("  -> [🖥 Desktop Widgets]: Đã kích hoạt khôi phục các widget hiển thị.");
            Console.WriteLine("[OmniWidget] Phím tắt Ghost Mode toàn cục: Ctrl + Alt + W.");
            Console.WriteLine("[OmniWidget] (Ứng dụng chạy thường trú trên khay hệ thống và Dynamic Island)\n");
        }
        catch (Exception ex)
        {
            File.AppendAllText(LogFile, $"[FATAL ERROR] {ex}\n");
            Console.WriteLine($"[OmniWidget ERROR] {ex.Message}");
            System.Windows.MessageBox.Show($"OmniWidget gặp lỗi khi khởi động:\n\n{ex.Message}\n\nChi tiết tại: {LogFile}", 
                "OmniWidget Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void StartAuraDeskClock(string layoutPath)
    {
        _logFile = Path.ChangeExtension(layoutPath, ".log");
        try
        {
            var services = new ServiceCollection();
            ConfigureServices(services);
            services.AddSingleton<IWidgetStorageService>(_ => new WidgetStorageService(layoutPath));
            Services = services.BuildServiceProvider();

            var gamingMode = Services.GetRequiredService<IGamingModeService>();
            gamingMode.StartMonitoring();
            var windowManager = Services.GetRequiredService<IWidgetWindowManager>();
            const string clockId = "omniwidget.base.clock";
            windowManager.ShowWidget(clockId);
            if (!windowManager.IsWidgetOpen(clockId))
            {
                Shutdown(1);
                return;
            }

            // AuraDesk owns the write end. EOF also handles an unexpected parent exit.
            _ = Task.Run(() =>
            {
                try
                {
                    using var input = Console.OpenStandardInput();
                    input.ReadByte();
                }
                finally
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        windowManager.HideWidget(clockId);
                        Shutdown();
                    }));
                }
            });

            using var output = Console.OpenStandardOutput();
            output.WriteByte(1);
            output.Flush();
        }
        catch (Exception ex)
        {
            File.AppendAllText(_logFile, $"{ex}{Environment.NewLine}");
            Shutdown(1);
        }
    }

    private void StartAuraDeskWidgetHost(string layoutPath)
    {
        _logFile = Path.ChangeExtension(layoutPath, ".log");
        try
        {
            // Small desktop widget surfaces use less private memory without WPF hardware rendering.
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
            var services = new ServiceCollection();
            ConfigureServices(services);
            services.AddSingleton<IWidgetStorageService>(_ => new WidgetStorageService(
                layoutPath, WidgetStorageService.StandaloneLayoutPath));
            Services = services.BuildServiceProvider();
            Services.GetRequiredService<IGamingModeService>().StartMonitoring();
            var manager = Services.GetRequiredService<IWidgetWindowManager>();
            var widgetIds = new BasePackModule().Widgets
                .Select(widget => widget.Id)
                .Where(WidgetRestorePlanner.IsSupported)
                .ToHashSet(StringComparer.Ordinal);

            _ = Task.Run(async () =>
            {
                try
                {
                    using var input = new StreamReader(Console.OpenStandardInput());
                    using var output = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
                    await output.WriteLineAsync("ready");
                    while (await input.ReadLineAsync() is { Length: > 1 } command)
                    {
                        var id = command[1..];
                        bool accepted = false;
                        if (widgetIds.Contains(id) && command[0] is '+' or '-')
                        {
                            accepted = await Dispatcher.InvokeAsync(() =>
                            {
                                bool enabled = command[0] == '+';
                                if (enabled)
                                    manager.ShowWidget(id);
                                else
                                    manager.HideWidget(id);
                                return manager.IsWidgetOpen(id) == enabled;
                            });
                        }
                        await output.WriteLineAsync(accepted ? "ok" : "error");
                    }
                }
                catch (Exception ex)
                {
                    File.AppendAllText(_logFile, $"{ex}{Environment.NewLine}");
                }
                finally
                {
                    await Dispatcher.InvokeAsync(() =>
                    {
                        manager.HideAllWidgets();
                        Shutdown();
                    });
                }
            });
        }
        catch (Exception ex)
        {
            File.AppendAllText(_logFile, $"{ex}{Environment.NewLine}");
            Shutdown(1);
        }
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        // Core Services
        services.AddSingleton<IWindowService, WindowService>();
        services.AddSingleton<IGamingModeService, GamingModeService>();
        services.AddSingleton<ISnappingEngine, SnappingEngine>();
        services.AddSingleton<IWidgetStorageService, WidgetStorageService>();
        services.AddSingleton<IGlobalShortcutService, GlobalShortcutService>();
        services.AddSingleton<IChameleonColorEngine, ChameleonColorEngine>();

        // UI & Themes
        services.AddSingleton<IThemeManager, ThemeManager>();

        // Store & Licensing Services
        services.AddSingleton<IOfflineLicenseCache, OfflineLicenseCache>();
        services.AddSingleton<IStoreLicenseService, StoreLicenseService>();
        services.AddSingleton<ITrialManager, TrialManager>();

        // Widget Pack Services (Study & Local Pack Storage)
        services.AddSingleton<IDeadlineStorageService, DeadlineStorageService>();
        services.AddSingleton<IScheduleStorageService, ScheduleStorageService>();

        // Desktop Widget Window Manager
        services.AddSingleton<IWidgetWindowManager, WidgetWindowManager>();

        // Diagnostics & Performance Profiling
        services.AddSingleton<IWidgetPerformanceProfiler, WidgetPerformanceProfiler>();

        // App Features: Startup, 1-Click Makeover, System Tray, Dashboard Coordinator, Dynamic Island
        services.AddSingleton<IStartupService, StartupService>();
        services.AddSingleton<IDesktopMakeoverService, DesktopMakeoverService>();
        services.AddSingleton<ISystemTrayManager, SystemTrayManager>();
        services.AddSingleton<IDashboardCoordinator, DashboardCoordinator>();
        services.AddSingleton<IDynamicIslandService, DynamicIslandService>();

        // Views & ViewModels
        services.AddTransient<DashboardViewModel>();
        services.AddTransient<DashboardWindow>();

        // Base Pack Widgets & StandBy XL (Views, ViewModels, Definitions)
        services.AddTransient<DigitalClockWidgetViewModel>();
        services.AddTransient<DigitalClockWidgetView>();
        services.AddTransient<StandByClockXLWidgetViewModel>();
        services.AddTransient<StandByClockXLWidgetView>();
        services.AddTransient<StandByCalendarWidgetViewModel>();
        services.AddTransient<StandByCalendarWidgetView>();
        services.AddSingleton<StandByClockXLDefinition>();
        services.AddSingleton<StandByCalendarDefinition>();
        services.AddTransient<WorldClockTrioWidgetViewModel>();
        services.AddTransient<WorldClockTrioWidgetView>();
        services.AddTransient<SystemMonitorStandByWidgetViewModel>();
        services.AddTransient<SystemMonitorStandByWidgetView>();
        services.AddSingleton<WorldClockTrioDefinition>();
        services.AddSingleton<SystemMonitorStandByDefinition>();

        // Lumen Bento Widgets
        services.AddTransient<StickyNotesWidgetViewModel>();
        services.AddTransient<StickyNotesWidgetView>();
        services.AddTransient<AppDockWidgetViewModel>();
        services.AddTransient<AppDockWidgetView>();
        services.AddTransient<ControlCenterWidgetViewModel>();
        services.AddTransient<ControlCenterWidgetView>();
        services.AddTransient<MusicCoverflowWidgetViewModel>();
        services.AddTransient<MusicCoverflowWidgetView>();

        // Dynamic Island Layer A
        services.AddTransient<DynamicIslandViewModel>();
        services.AddTransient<IDynamicIslandWindow, DynamicIslandWindow>();
        services.AddTransient<DynamicIslandWindow>();
    }

    public static void DisposeServices()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        if (Services is IDisposable d)
        {
            d.Dispose();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (File.Exists(_logFile))
        {
            File.AppendAllText(_logFile, $"[EXIT] App exited with code {e.ApplicationExitCode}\n");
        }
        DisposeServices();
        base.OnExit(e);
    }
}
