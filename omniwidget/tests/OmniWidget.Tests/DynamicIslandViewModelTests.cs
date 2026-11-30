using System;
using System.ComponentModel;
using OmniWidget.App.Island.Models;
using OmniWidget.App.Island.ViewModels;
using OmniWidget.Core.PowerAndPerformance;
using Xunit;

namespace OmniWidget.Tests;

public class DynamicIslandViewModelTests
{
    private class FakeGamingModeService : IGamingModeService
    {
        public bool IsFullscreenAppActive { get; set; }
        public int ListenerCount => StateChanged?.GetInvocationList().Length ?? 0;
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
    public void InitialState_And_Dimensions_AreCorrect()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new DynamicIslandViewModel(gaming);

        Assert.Equal(IslandDisplayState.Compact, vm.CurrentState);
        Assert.Equal(IslandDimensions.CompactWidth, vm.TargetWidth);
        Assert.Equal(IslandDimensions.CompactHeight, vm.TargetHeight);
        Assert.Equal(180.0, vm.TargetWidth);
        Assert.Equal(36.0, vm.TargetHeight);
        Assert.Equal(IslandActivityType.None, vm.PrimaryActivity);
        Assert.Equal(IslandActivityType.None, vm.SecondaryActivity);
        Assert.False(vm.HasSecondaryActivity);
        Assert.True(vm.IsMotionEnabled);
        Assert.True(vm.IsMinuteTimerActive);
        Assert.False(string.IsNullOrWhiteSpace(vm.CurrentTimeText));
    }

    [Fact]
    public void Hover_Expand_Collapse_Transitions_And_Dimensions_WorkAsExpected()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new DynamicIslandViewModel(gaming);

        // Peek from Compact to Hover
        vm.Peek();
        Assert.Equal(IslandDisplayState.Hover, vm.CurrentState);
        Assert.Equal(IslandDimensions.HoverWidth, vm.TargetWidth);
        Assert.Equal(IslandDimensions.HoverHeight, vm.TargetHeight);
        Assert.Equal(206.0, vm.TargetWidth);
        Assert.Equal(42.0, vm.TargetHeight);

        // Peek again does not change Hover
        vm.Peek();
        Assert.Equal(IslandDisplayState.Hover, vm.CurrentState);

        // Collapse returns to Compact
        vm.Collapse();
        Assert.Equal(IslandDisplayState.Compact, vm.CurrentState);
        Assert.Equal(180.0, vm.TargetWidth);
        Assert.Equal(36.0, vm.TargetHeight);

        // ToggleExpanded: Compact -> Expanded
        vm.ToggleExpanded();
        Assert.Equal(IslandDisplayState.Expanded, vm.CurrentState);
        Assert.Equal(IslandDimensions.ExpandedWidth, vm.TargetWidth);
        Assert.Equal(IslandDimensions.ExpandedHeight, vm.TargetHeight);
        Assert.Equal(380.0, vm.TargetWidth);
        Assert.Equal(160.0, vm.TargetHeight);

        // ToggleExpanded again: Expanded -> Compact
        vm.ToggleExpanded();
        Assert.Equal(IslandDisplayState.Compact, vm.CurrentState);
    }

    [Fact]
    public void Split_Secondary_And_Clear_Behavior_FollowsRules()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new DynamicIslandViewModel(gaming);

        // Secondary activity when Primary is None does not trigger Split
        vm.SetSecondaryActivity(IslandActivityType.Pomodoro);
        Assert.Equal(IslandActivityType.Pomodoro, vm.SecondaryActivity);
        Assert.True(vm.HasSecondaryActivity);
        Assert.Equal(IslandDisplayState.Compact, vm.CurrentState); // Remains compact because primary == None

        // Now activate primary
        vm.ActivateActivity(IslandActivityType.Media);
        Assert.Equal(IslandActivityType.Media, vm.PrimaryActivity);
        // Since secondary is active, activating primary transitions to Split
        Assert.Equal(IslandDisplayState.Split, vm.CurrentState);
        Assert.Equal(IslandDimensions.SplitWidth, vm.TargetWidth);
        Assert.Equal(IslandDimensions.SplitHeight, vm.TargetHeight);
        Assert.Equal(432.0, vm.TargetWidth);
        Assert.Equal(160.0, vm.TargetHeight);

        // Clearing secondary returns to Expanded if currently Split
        vm.ClearSecondaryActivity();
        Assert.Equal(IslandActivityType.None, vm.SecondaryActivity);
        Assert.False(vm.HasSecondaryActivity);
        Assert.Equal(IslandDisplayState.Expanded, vm.CurrentState);
        Assert.Equal(380.0, vm.TargetWidth);
        Assert.Equal(160.0, vm.TargetHeight);

        // Setting secondary again when primary is active transitions back to Split
        vm.SetSecondaryActivity(IslandActivityType.StudyLocal);
        Assert.Equal(IslandDisplayState.Split, vm.CurrentState);

        // Setting secondary to None behaves as ClearSecondaryActivity
        vm.SetSecondaryActivity(IslandActivityType.None);
        Assert.Equal(IslandActivityType.None, vm.SecondaryActivity);
        Assert.Equal(IslandDisplayState.Expanded, vm.CurrentState);

        // Invalid enum throws exception
        Assert.Throws<InvalidEnumArgumentException>(() => vm.ActivateActivity((IslandActivityType)999));
        Assert.Throws<InvalidEnumArgumentException>(() => vm.SetSecondaryActivity((IslandActivityType)999));
    }

    [Fact]
    public void Media_And_Pomodoro_Commands_UpdateStateAccurately()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new DynamicIslandViewModel(gaming);

        // Media command
        bool initialMediaPlaying = vm.IsMediaPlaying;
        vm.ToggleMediaPlayback();
        Assert.NotEqual(initialMediaPlaying, vm.IsMediaPlaying);
        vm.ToggleMediaPlayback();
        Assert.Equal(initialMediaPlaying, vm.IsMediaPlaying);

        // Pomodoro commands
        Assert.Equal(25, vm.PomodoroRemainingMinutesProperty);
        Assert.Equal(1.0, vm.PomodoroProgress);

        vm.AddPomodoroFiveMinutes();
        Assert.Equal(30, vm.PomodoroRemainingMinutesProperty);
        Assert.True(vm.PomodoroProgress > 0);

        vm.ResetPomodoro();
        Assert.Equal(25, vm.PomodoroRemainingMinutesProperty);
        Assert.Equal(1.0, vm.PomodoroProgress);
    }

    [Fact]
    public void OpenControlCenter_Event_FiresProperly()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new DynamicIslandViewModel(gaming);

        int eventFiredCount = 0;
        vm.OpenControlCenterRequested += (s, e) => eventFiredCount++;

        vm.OpenControlCenter();
        Assert.Equal(1, eventFiredCount);

        vm.OpenControlCenter();
        Assert.Equal(2, eventFiredCount);
    }

    [Fact]
    public void GamingFreeze_And_Unfreeze_ControlsTimer_And_MotionFlag_WithoutSleeps()
    {
        var gaming = new FakeGamingModeService();
        using var vm = new DynamicIslandViewModel(gaming);

        Assert.True(vm.IsMotionEnabled);
        Assert.True(vm.IsMinuteTimerActive);
        Assert.False(vm.IsFrozen);

        // Trigger Fullscreen Gaming mode
        gaming.TriggerStateChange(true);
        Assert.True(vm.IsFrozen);
        Assert.False(vm.IsMotionEnabled);
        Assert.False(vm.IsMinuteTimerActive); // 0% CPU - timer stopped immediately

        // Trigger Exit Fullscreen Gaming mode
        gaming.TriggerStateChange(false);
        Assert.False(vm.IsFrozen);
        Assert.True(vm.IsMotionEnabled);
        Assert.True(vm.IsMinuteTimerActive); // Timer safely resumed without duplicates

        // Manual deterministic time refresh
        vm.RefreshTime();
        Assert.False(string.IsNullOrWhiteSpace(vm.CurrentTimeText));
        Assert.False(string.IsNullOrWhiteSpace(vm.LunarDate));
    }

    [Fact]
    public void Dispose_UnsubscribesSafely_And_IsIdempotent()
    {
        var gaming = new FakeGamingModeService();
        var vm = new DynamicIslandViewModel(gaming);

        Assert.Equal(1, gaming.ListenerCount);
        Assert.True(vm.IsMinuteTimerActive);

        // First Dispose
        vm.Dispose();
        Assert.Equal(0, gaming.ListenerCount);
        Assert.False(vm.IsMinuteTimerActive);

        // Second Dispose (Idempotent, no exception)
        var exception = Record.Exception(() => vm.Dispose());
        Assert.Null(exception);
        Assert.Equal(0, gaming.ListenerCount);
    }
}
