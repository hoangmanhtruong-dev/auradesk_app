using System;
using System.Windows;
using OmniWidget.App.Services;
using Xunit;

namespace OmniWidget.Tests;

public class DynamicIslandServiceTests
{
    private class FakeDynamicIslandWindow : IDynamicIslandWindow
    {
        public int ShowCallCount { get; private set; }
        public int CloseCallCount { get; private set; }

        public event EventHandler? Closed;
        public event EventHandler? OpenControlCenterRequested;

        public void Show()
        {
            ShowCallCount++;
        }

        public void Close()
        {
            CloseCallCount++;
            Closed?.Invoke(this, EventArgs.Empty);
        }

        public void RaiseOpenControlCenterRequested()
        {
            OpenControlCenterRequested?.Invoke(this, EventArgs.Empty);
        }

        public void SimulateUserClose()
        {
            Closed?.Invoke(this, EventArgs.Empty);
        }
    }

    private class FakeDashboardCoordinator : IDashboardCoordinator
    {
        public bool IsDashboardOpen => ShowOrActivateDashboardCallCount > 0;
        public IDashboardWindow? CurrentWindow => null;
        public int ShowOrActivateDashboardCallCount { get; private set; }
        public int CloseDashboardCallCount { get; private set; }

        public void ShowOrActivateDashboard()
        {
            ShowOrActivateDashboardCallCount++;
        }

        public void CloseDashboard()
        {
            CloseDashboardCallCount++;
        }
    }

    [Fact]
    public void DynamicIslandService_ShowIsland_CreatesSingleInstanceAndOpens()
    {
        int factoryCallCount = 0;
        var window = new FakeDynamicIslandWindow();
        var coordinator = new FakeDashboardCoordinator();

        using var service = new DynamicIslandService(
            () =>
            {
                factoryCallCount++;
                return window;
            },
            coordinator);

        Assert.False(service.IsOpen);

        service.ShowIsland();

        Assert.True(service.IsOpen);
        Assert.Equal(1, factoryCallCount);
        Assert.Equal(1, window.ShowCallCount);
    }

    [Fact]
    public void DynamicIslandService_ShowIsland_ReentrantCallDoesNotDuplicateInstance()
    {
        int factoryCallCount = 0;
        var window = new FakeDynamicIslandWindow();
        var coordinator = new FakeDashboardCoordinator();

        using var service = new DynamicIslandService(
            () =>
            {
                factoryCallCount++;
                return window;
            },
            coordinator);

        service.ShowIsland();
        service.ShowIsland();
        service.ShowIsland();

        Assert.True(service.IsOpen);
        Assert.Equal(1, factoryCallCount);
        Assert.Equal(3, window.ShowCallCount);
    }

    [Fact]
    public void DynamicIslandService_OpenControlCenterRequested_ForwardsToDashboardCoordinator()
    {
        var window = new FakeDynamicIslandWindow();
        var coordinator = new FakeDashboardCoordinator();

        using var service = new DynamicIslandService(() => window, coordinator);

        service.ShowIsland();
        Assert.Equal(0, coordinator.ShowOrActivateDashboardCallCount);

        window.RaiseOpenControlCenterRequested();
        Assert.Equal(1, coordinator.ShowOrActivateDashboardCallCount);

        window.RaiseOpenControlCenterRequested();
        Assert.Equal(2, coordinator.ShowOrActivateDashboardCallCount);
    }

    [Fact]
    public void DynamicIslandService_UserClose_ClearsReference_AndNextShowRecreates()
    {
        int factoryCallCount = 0;
        FakeDynamicIslandWindow? lastCreatedWindow = null;
        var coordinator = new FakeDashboardCoordinator();

        using var service = new DynamicIslandService(
            () =>
            {
                factoryCallCount++;
                lastCreatedWindow = new FakeDynamicIslandWindow();
                return lastCreatedWindow;
            },
            coordinator);

        service.ShowIsland();
        Assert.True(service.IsOpen);
        Assert.Equal(1, factoryCallCount);
        var firstWindow = lastCreatedWindow!;

        // User closes window directly
        firstWindow.SimulateUserClose();

        Assert.False(service.IsOpen);

        // Next Show recreates a new window instance
        service.ShowIsland();
        Assert.True(service.IsOpen);
        Assert.Equal(2, factoryCallCount);
        Assert.NotSame(firstWindow, lastCreatedWindow);

        // Event on first window should no longer affect coordinator
        firstWindow.RaiseOpenControlCenterRequested();
        Assert.Equal(0, coordinator.ShowOrActivateDashboardCallCount);

        // Event on new window works
        lastCreatedWindow!.RaiseOpenControlCenterRequested();
        Assert.Equal(1, coordinator.ShowOrActivateDashboardCallCount);
    }

    [Fact]
    public void DynamicIslandService_CloseIsland_ClosesAndUnsubscribes()
    {
        var window = new FakeDynamicIslandWindow();
        var coordinator = new FakeDashboardCoordinator();

        using var service = new DynamicIslandService(() => window, coordinator);

        service.ShowIsland();
        Assert.True(service.IsOpen);

        service.CloseIsland();
        Assert.False(service.IsOpen);
        Assert.Equal(1, window.CloseCallCount);

        // Events after close do not trigger coordinator
        window.RaiseOpenControlCenterRequested();
        Assert.Equal(0, coordinator.ShowOrActivateDashboardCallCount);
    }

    [Fact]
    public void DynamicIslandService_Dispose_IsIdempotent_ClosesAndUnsubscribes()
    {
        var window = new FakeDynamicIslandWindow();
        var coordinator = new FakeDashboardCoordinator();

        var service = new DynamicIslandService(() => window, coordinator);

        service.ShowIsland();
        Assert.True(service.IsOpen);

        service.Dispose();
        Assert.False(service.IsOpen);
        Assert.Equal(1, window.CloseCallCount);

        // Idempotent dispose: subsequent calls do nothing and don't throw
        service.Dispose();
        service.Dispose();
        Assert.Equal(1, window.CloseCallCount);

        // ShowIsland after dispose is no-op
        service.ShowIsland();
        Assert.False(service.IsOpen);

        // Events do not fire
        window.RaiseOpenControlCenterRequested();
        Assert.Equal(0, coordinator.ShowOrActivateDashboardCallCount);
    }
}
