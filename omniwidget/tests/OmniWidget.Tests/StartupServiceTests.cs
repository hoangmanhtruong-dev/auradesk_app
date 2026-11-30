using System;
using Microsoft.Win32;
using OmniWidget.App.Services;
using Xunit;

namespace OmniWidget.Tests;

public class StartupServiceTests
{
    private const string TestSubKey = @"Software\OmniWidgetTests\Run";
    private const string TestAppName = "OmniWidgetTestInstance";
    private const string TestExePath = @"C:\Program Files\OmniWidget\OmniWidget.exe";

    [Fact]
    public void StartupService_InitiallyDisabled_WhenNoRegistryKey()
    {
        CleanupTestRegistry();
        try
        {
            var service = new StartupService(TestAppName, TestSubKey, TestExePath);
            Assert.False(service.IsRunAtStartupEnabled());
        }
        finally
        {
            CleanupTestRegistry();
        }
    }

    [Fact]
    public void StartupService_EnableAndDisable_WorksCorrectlyInRegistry()
    {
        CleanupTestRegistry();
        try
        {
            var service = new StartupService(TestAppName, TestSubKey, TestExePath);

            // 1. Bật khởi động cùng Windows
            service.SetRunAtStartup(true);
            Assert.True(service.IsRunAtStartupEnabled());

            // Kiểm tra trực tiếp giá trị trong Registry
            using (var key = Registry.CurrentUser.OpenSubKey(TestSubKey, writable: false))
            {
                Assert.NotNull(key);
                var val = key.GetValue(TestAppName) as string;
                Assert.Equal($"\"{TestExePath}\"", val);
            }

            // 2. Tắt khởi động cùng Windows
            service.SetRunAtStartup(false);
            Assert.False(service.IsRunAtStartupEnabled());

            using (var key = Registry.CurrentUser.OpenSubKey(TestSubKey, writable: false))
            {
                Assert.NotNull(key);
                var val = key.GetValue(TestAppName);
                Assert.Null(val);
            }
        }
        finally
        {
            CleanupTestRegistry();
        }
    }

    private static void CleanupTestRegistry()
    {
        try
        {
            using var baseKey = Registry.CurrentUser.OpenSubKey(@"Software\OmniWidgetTests", writable: true);
            if (baseKey != null)
            {
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\OmniWidgetTests", throwOnMissingSubKey: false);
            }
        }
        catch { }
    }
}
