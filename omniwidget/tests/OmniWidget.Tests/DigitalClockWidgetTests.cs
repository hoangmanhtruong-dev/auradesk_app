using System;
using System.IO;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.Packs.Base.ViewModels;
using Xunit;

namespace OmniWidget.Tests;

public class DigitalClockWidgetTests
{
    private class FakeGamingModeService : IGamingModeService
    {
        public bool IsFullscreenAppActive { get; set; }
        public event EventHandler<GamingModeEventArgs>? StateChanged;

        public void StartMonitoring() { }
        public void StopMonitoring() { }
        public void Dispose() { }

        public void TriggerStateChange(bool active)
        {
            IsFullscreenAppActive = active;
            StateChanged?.Invoke(this, new GamingModeEventArgs(active, "game.exe"));
        }
    }

    [Fact]
    public void DefaultState_Is24HourFormat_AndCorrectLabel()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new DigitalClockWidgetViewModel(gaming);

        Assert.True(vm.Is24HourFormat);
        Assert.Equal("24H", vm.TimeFormatLabel);
    }

    [Fact]
    public void ToggleTimeFormat_SwitchesBetween24HAnd12H()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new DigitalClockWidgetViewModel(gaming);

        // Test with a known 20:39 time
        var eveningTime = new DateTime(2026, 11, 15, 20, 39, 45);
        vm.UpdateTime(eveningTime);

        Assert.True(vm.Is24HourFormat);
        Assert.Equal("24H", vm.TimeFormatLabel);
        Assert.Equal("20:39", vm.TimeHoursMinutes);

        // Act: Toggle to 12H
        vm.ToggleTimeFormatCommand.Execute(null);

        Assert.False(vm.Is24HourFormat);
        Assert.Equal("12H", vm.TimeFormatLabel);
        Assert.Equal(eveningTime.ToString("hh:mm"), vm.TimeHoursMinutes);
        Assert.Equal("08:39", vm.TimeHoursMinutes);

        // Act: Toggle back to 24H
        vm.ToggleTimeFormatCommand.Execute(null);

        Assert.True(vm.Is24HourFormat);
        Assert.Equal("24H", vm.TimeFormatLabel);
        Assert.Equal("20:39", vm.TimeHoursMinutes);
    }

    [Fact]
    public void SecondsProgress_AndTicks_AreCorrectlyBoundedAndUpdated()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new DigitalClockWidgetViewModel(gaming);

        // 1. Second 5
        vm.UpdateTime(new DateTime(2026, 11, 15, 14, 20, 5));
        Assert.Equal(5, vm.SecondsProgress);
        Assert.Equal(":05", vm.TimeSeconds);
        Assert.True(vm.IsTick1Active);
        Assert.False(vm.IsTick2Active);
        Assert.False(vm.IsTick3Active);
        Assert.False(vm.IsTick4Active);
        Assert.False(vm.IsTick5Active);
        Assert.False(vm.IsTick6Active);

        // 2. Second 25
        vm.UpdateTime(new DateTime(2026, 11, 15, 14, 20, 25));
        Assert.Equal(25, vm.SecondsProgress);
        Assert.Equal(":25", vm.TimeSeconds);
        Assert.True(vm.IsTick1Active);
        Assert.True(vm.IsTick2Active);
        Assert.True(vm.IsTick3Active);
        Assert.False(vm.IsTick4Active);
        Assert.False(vm.IsTick5Active);
        Assert.False(vm.IsTick6Active);

        // 3. Second 55
        vm.UpdateTime(new DateTime(2026, 11, 15, 14, 20, 55));
        Assert.Equal(55, vm.SecondsProgress);
        Assert.Equal(":55", vm.TimeSeconds);
        Assert.True(vm.IsTick1Active);
        Assert.True(vm.IsTick2Active);
        Assert.True(vm.IsTick3Active);
        Assert.True(vm.IsTick4Active);
        Assert.True(vm.IsTick5Active);
        Assert.True(vm.IsTick6Active);
    }

    [Fact]
    public void GamingMode_FreezeAndUnfreeze_SafelyStopsAndRestoresClock()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new DigitalClockWidgetViewModel(gaming);

        Assert.False(vm.IsFrozen);

        // Simulate Fullscreen game start -> 0% CPU
        gaming.TriggerStateChange(true);
        Assert.True(vm.IsFrozen);

        // Simulate Game exit -> Unfreeze and restore time
        gaming.TriggerStateChange(false);
        Assert.False(vm.IsFrozen);
    }

    [Fact]
    public void Dispose_IsIdempotentAndSafe()
    {
        var gaming = new FakeGamingModeService();
        var vm = new DigitalClockWidgetViewModel(gaming);

        // First dispose
        vm.Dispose();

        // Second dispose should not throw
        var ex = Record.Exception(() => vm.Dispose());
        Assert.Null(ex);
    }

    [Fact]
    public void XamlSpecification_VerifiesHardwareStandByDesignConstraints()
    {
        // Locate DigitalClockWidgetView.xaml
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        var slnDir = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", ".."));
        var xamlPath = Path.Combine(slnDir, "src", "OmniWidget.Packs", "Base", "Views", "DigitalClockWidgetView.xaml");

        Assert.True(File.Exists(xamlPath), $"XAML file must exist at {xamlPath}");
        var xamlContent = File.ReadAllText(xamlPath);

        // 1. Footprint: Width=172 Height=80 DIPs
        Assert.Contains("Width=\"172\"", xamlContent);
        Assert.Contains("Height=\"80\"", xamlContent);

        // 2. Opaque vertical gradient chassis #0D0D10 to #121215
        Assert.Contains("#0D0D10", xamlContent);
        Assert.Contains("#121215", xamlContent);

        // 3. 20 DIP continuous-looking squircle corner
        Assert.Contains("CornerRadius=\"20\"", xamlContent);

        // 4. 1 DIP #1AFFFFFF machined outer bezel and #14FFFFFF inner top highlight
        Assert.Contains("#1AFFFFFF", xamlContent);
        Assert.Contains("#14FFFFFF", xamlContent);

        // 5. Signal orange #FF6B00 for seconds stamp and active Braun ticks
        Assert.Contains("#FF6B00", xamlContent);

        // 6. Recessed #1C1C21 technical stamp
        Assert.Contains("#1C1C21", xamlContent);

        // 7. Header live green LED #10B981 and exact label LIVE CLOCK
        Assert.Contains("#10B981", xamlContent);
        Assert.Contains("LIVE CLOCK", xamlContent);

        // 8. DayOfWeek and FormattedDate bindings preserved
        Assert.Contains("{Binding DayOfWeek}", xamlContent);
        Assert.Contains("{Binding FormattedDate}", xamlContent);
        Assert.Contains("{Binding TimeHoursMinutes}", xamlContent);
        Assert.Contains("{Binding TimeSeconds}", xamlContent);

        // 9. NO prohibited software effects
        Assert.DoesNotContain("DropShadowEffect", xamlContent);
        Assert.DoesNotContain("BlurEffect", xamlContent);
        Assert.DoesNotContain("BitmapEffect", xamlContent);

        // 10. NO continuous repeating animations in XAML (0% CPU compliant)
        Assert.DoesNotContain("RepeatBehavior=\"Forever\"", xamlContent);
    }
}
