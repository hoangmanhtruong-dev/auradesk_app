using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.UI.ViewModels;

namespace OmniWidget.Packs.Base.ViewModels;

internal static class SystemMonitorNative
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct FILETIME
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetSystemTimes(
        out FILETIME lpIdleTime,
        out FILETIME lpKernelTime,
        out FILETIME lpUserTime);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    internal struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [DllImport("kernel32.dll")]
    internal static extern ulong GetTickCount64();
}

public partial class SystemMonitorStandByWidgetViewModel : WidgetViewModelBase
{
    [ObservableProperty]
    private double _cpuPercent;

    [ObservableProperty]
    private string _cpuPercentText = "0%";

    [ObservableProperty]
    private double _ramPercent;

    [ObservableProperty]
    private string _ramPercentText = "0%";

    [ObservableProperty]
    private string _ramDetailText = "0.0 / 0.0 GB";

    [ObservableProperty]
    private double _appMemoryMb;

    [ObservableProperty]
    private string _appMemoryText = "0.0 MB";

    [ObservableProperty]
    private string _uptimeText = "00h 00m";

    [ObservableProperty]
    private string _statusText = "OPTIMIZED • 0% CPU READY";

    [ObservableProperty]
    private bool _isAvailable = true;

    private PeriodicTimer? _timer;
    private CancellationTokenSource? _cts;
    private bool _isDisposed;

    // CPU sampling state
    private ulong _prevIdleTime;
    private ulong _prevKernelTime;
    private ulong _prevUserTime;
    private bool _hasPrevTimes;

    public SystemMonitorStandByWidgetViewModel(IGamingModeService gamingModeService) : base(gamingModeService)
    {
        SampleMetrics();
        StartMonitorTimer();
    }

    private static ulong ToUInt64(SystemMonitorNative.FILETIME ft) =>
        ((ulong)ft.dwHighDateTime << 32) | ft.dwLowDateTime;

    private double CalculateCpuUsage()
    {
        try
        {
            if (!SystemMonitorNative.GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
            {
                return 0.0;
            }

            ulong idle = ToUInt64(idleFt);
            ulong kernel = ToUInt64(kernelFt);
            ulong user = ToUInt64(userFt);

            if (!_hasPrevTimes)
            {
                _prevIdleTime = idle;
                _prevKernelTime = kernel;
                _prevUserTime = user;
                _hasPrevTimes = true;
                return 0.0;
            }

            ulong idleDelta = idle >= _prevIdleTime ? idle - _prevIdleTime : 0;
            ulong kernelDelta = kernel >= _prevKernelTime ? kernel - _prevKernelTime : 0;
            ulong userDelta = user >= _prevUserTime ? user - _prevUserTime : 0;

            _prevIdleTime = idle;
            _prevKernelTime = kernel;
            _prevUserTime = user;

            // In Windows NT kernel time includes idle time
            ulong totalDelta = kernelDelta + userDelta;
            if (totalDelta == 0) return 0.0;

            if (totalDelta < idleDelta) return 0.0;

            ulong usedDelta = totalDelta - idleDelta;
            double percent = (usedDelta * 100.0) / totalDelta;
            return Math.Clamp(percent, 0.0, 100.0);
        }
        catch
        {
            return 0.0;
        }
    }

    private (double percent, string detailText) GetRamStatus()
    {
        try
        {
            var mem = new SystemMonitorNative.MEMORYSTATUSEX();
            mem.dwLength = (uint)Marshal.SizeOf(mem);
            if (SystemMonitorNative.GlobalMemoryStatusEx(ref mem))
            {
                double totalGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
                double usedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024.0 * 1024.0);
                return (mem.dwMemoryLoad, $"{usedGb:F1} / {totalGb:F1} GB");
            }
        }
        catch { }
        return (0.0, "0.0 / 0.0 GB");
    }

    private (double mb, string text) GetAppMemory()
    {
        try
        {
            using var proc = Process.GetCurrentProcess();
            proc.Refresh();
            double mb = proc.WorkingSet64 / (1024.0 * 1024.0);
            return (mb, $"{mb:F1} MB");
        }
        catch
        {
            return (0.0, "0.0 MB");
        }
    }

    private string GetSystemUptime()
    {
        try
        {
            ulong ms = SystemMonitorNative.GetTickCount64();
            var ts = TimeSpan.FromMilliseconds(ms);
            if (ts.TotalDays >= 1)
            {
                return $"{(int)ts.TotalDays}d {ts.Hours:D2}h {ts.Minutes:D2}m";
            }
            return $"{ts.Hours:D2}h {ts.Minutes:D2}m";
        }
        catch
        {
            return "00h 00m";
        }
    }

    public void SampleMetrics(
        double? customCpu = null,
        double? customRam = null,
        string? customRamDetail = null,
        double? customAppRam = null,
        string? customUptime = null)
    {
        try
        {
            if (customCpu.HasValue)
            {
                CpuPercent = Math.Clamp(customCpu.Value, 0.0, 100.0);
                CpuPercentText = $"{(int)Math.Round(CpuPercent)}%";
            }
            else
            {
                CpuPercent = CalculateCpuUsage();
                CpuPercentText = $"{(int)Math.Round(CpuPercent)}%";
            }

            if (customRam.HasValue)
            {
                RamPercent = Math.Clamp(customRam.Value, 0.0, 100.0);
                RamPercentText = $"{(int)Math.Round(RamPercent)}%";
                RamDetailText = customRamDetail ?? $"{RamPercent:F0}%";
            }
            else
            {
                var (ramP, ramD) = GetRamStatus();
                RamPercent = Math.Clamp(ramP, 0.0, 100.0);
                RamPercentText = $"{(int)Math.Round(RamPercent)}%";
                RamDetailText = ramD;
            }

            if (customAppRam.HasValue)
            {
                AppMemoryMb = customAppRam.Value;
                AppMemoryText = $"{AppMemoryMb:F1} MB";
            }
            else
            {
                var (appMb, appTxt) = GetAppMemory();
                AppMemoryMb = appMb;
                AppMemoryText = appTxt;
            }

            UptimeText = customUptime ?? GetSystemUptime();
            StatusText = "OPTIMIZED • 0% CPU READY";
            IsAvailable = true;
        }
        catch
        {
            IsAvailable = false;
            StatusText = "STANDBY • LOW POWER";
        }
    }

    private void StartMonitorTimer()
    {
        if (IsFrozen || _isDisposed) return;

        StopMonitorTimer();
        _cts = new CancellationTokenSource();
        // Polling around 2 seconds
        _timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        _ = RunMonitorLoopAsync(_timer, _cts.Token);
    }

    private void StopMonitorTimer()
    {
        try
        {
            _cts?.Cancel();
        }
        catch (ObjectDisposedException) { }

        _cts?.Dispose();
        _cts = null;

        _timer?.Dispose();
        _timer = null;
    }

    private async Task RunMonitorLoopAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                SampleMetrics();
            }
        }
        catch (OperationCanceledException) { }
    }

    protected override void OnFrozen()
    {
        // Gaming Mode: Dừng polling hoàn toàn về 0% CPU
        StopMonitorTimer();
    }

    protected override void OnUnfrozen()
    {
        // Khôi phục: Lấy mẫu tức thì và kích hoạt lại timer 2s
        SampleMetrics();
        StartMonitorTimer();
    }

    public override void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        StopMonitorTimer();
        base.Dispose();
        GC.SuppressFinalize(this);
    }
}
