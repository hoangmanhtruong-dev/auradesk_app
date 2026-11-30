using System;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace OmniWidget.App.Services;

public interface IStartupService
{
    bool IsRunAtStartupEnabled();
    void SetRunAtStartup(bool enable);
    string RegistrySubKey { get; }
    string ExecutablePath { get; }
}

public class StartupService : IStartupService
{
    public const string DefaultAppName = "OmniWidget";
    public const string DefaultRegistrySubKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private readonly string _appName;
    private readonly string _registrySubKey;
    private readonly string _executablePath;

    public string RegistrySubKey => _registrySubKey;
    public string ExecutablePath => _executablePath;

    public StartupService(
        string? appName = null,
        string? registrySubKey = null,
        string? executablePath = null)
    {
        _appName = appName ?? DefaultAppName;
        _registrySubKey = registrySubKey ?? DefaultRegistrySubKey;
        _executablePath = executablePath ?? ResolveDefaultExecutablePath();
    }

    private static string ResolveDefaultExecutablePath()
    {
        return Environment.ProcessPath 
            ?? Assembly.GetEntryAssembly()?.Location 
            ?? Assembly.GetExecutingAssembly().Location;
    }

    public bool IsRunAtStartupEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(_registrySubKey, writable: false);
            if (key == null) return false;

            var val = key.GetValue(_appName);
            return val != null;
        }
        catch
        {
            return false;
        }
    }

    public void SetRunAtStartup(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(_registrySubKey, writable: true)
                         ?? Registry.CurrentUser.CreateSubKey(_registrySubKey);

            if (key == null) return;

            if (enable)
            {
                string command = $"\"{_executablePath}\"";
                key.SetValue(_appName, command, RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue(_appName, throwOnMissingValue: false);
            }
        }
        catch
        {
            // Tránh crash nếu người dùng không đủ quyền registry
        }
    }
}
