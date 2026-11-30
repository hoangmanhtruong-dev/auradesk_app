using System;
using System.IO;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.Packs.StudyAndLocal.Models;
using OmniWidget.Packs.StudyAndLocal.Services;
using OmniWidget.Packs.StudyAndLocal.ViewModels;
using Xunit;

namespace OmniWidget.Tests;

public class StudentScheduleTests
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
            StateChanged?.Invoke(this, new GamingModeEventArgs(active, "test.exe"));
        }
    }

    [Fact]
    public void ScheduleStorageService_DefaultSchedule_ContainsClassesForWeekdays()
    {
        var defaults = ScheduleStorageService.CreateDefaultSchedule();
        Assert.NotEmpty(defaults);

        Assert.Contains(defaults, c => c.DayOfWeek == DayOfWeek.Monday);
        Assert.Contains(defaults, c => c.DayOfWeek == DayOfWeek.Tuesday);
        Assert.Contains(defaults, c => c.DayOfWeek == DayOfWeek.Wednesday);
        Assert.Contains(defaults, c => c.DayOfWeek == DayOfWeek.Thursday);
        Assert.Contains(defaults, c => c.DayOfWeek == DayOfWeek.Friday);
        Assert.Contains(defaults, c => c.DayOfWeek == DayOfWeek.Saturday);

        foreach (var item in defaults)
        {
            Assert.False(string.IsNullOrWhiteSpace(item.SubjectName));
            Assert.False(string.IsNullOrWhiteSpace(item.Room));
            Assert.False(string.IsNullOrWhiteSpace(item.StartTime));
            Assert.False(string.IsNullOrWhiteSpace(item.EndTime));
        }
    }

    [Fact]
    public void ScheduleStorageService_SaveAndLoad_PreservesSchedule()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"schedule_{Guid.NewGuid():N}.json");
        try
        {
            var service = new ScheduleStorageService(tempPath);
            var list = service.LoadSchedule();
            Assert.NotEmpty(list);

            var customClass = new ScheduleClassItem
            {
                DayOfWeek = DayOfWeek.Sunday,
                SubjectName = "Hội thảo Nghiên cứu Khoa học",
                Room = "Phòng Hội thảo Quốc tế",
                Lecturer = "GS. John Doe",
                StartTime = "09:00",
                EndTime = "11:30"
            };
            list.Add(customClass);
            service.SaveSchedule(list);

            var reloaded = service.LoadSchedule();
            Assert.Contains(reloaded, c => c.SubjectName == "Hội thảo Nghiên cứu Khoa học" && c.DayOfWeek == DayOfWeek.Sunday);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Fact]
    public void ViewModel_DayNavigation_CyclesCorrectly()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"schedule_{Guid.NewGuid():N}.json");
        try
        {
            var gaming = new FakeGamingModeService();
            var storage = new ScheduleStorageService(tempPath);
            var vm = new StudentScheduleWidgetViewModel(gaming, storage);

            var originalDay = vm.SelectedDay;

            vm.NextDay();
            int expectedNext = ((int)originalDay + 1) % 7;
            Assert.Equal((DayOfWeek)expectedNext, vm.SelectedDay);

            vm.PreviousDay();
            Assert.Equal(originalDay, vm.SelectedDay);

            vm.ResetToToday();
            Assert.Equal(DateTime.Today.DayOfWeek, vm.SelectedDay);

            // Freeze / Unfreeze
            gaming.TriggerStateChange(true);
            Assert.True(vm.IsFrozen);
            gaming.TriggerStateChange(false);
            Assert.False(vm.IsFrozen);

            vm.Dispose();
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Fact]
    public void ScheduleClassItem_StatusVisuals_ProduceExpectedValues()
    {
        var itemOngoing = new ScheduleClassItem
        {
            IsOngoing = true,
            StatusBadge = "Đang học (còn 30p)"
        };
        Assert.True(itemOngoing.HasStatusBadge);
        Assert.Equal("#2500E5FF", itemOngoing.BadgeBackground);
        Assert.Equal("#00E5FF", itemOngoing.BadgeForeground);
        Assert.Equal("#5500E5FF", itemOngoing.CardBorderBrush);
        Assert.Equal("#2200E5FF", itemOngoing.CardBackground);

        var itemUpcoming = new ScheduleClassItem
        {
            IsNextUpcoming = true,
            StatusBadge = "Vào lớp sau 15p"
        };
        Assert.True(itemUpcoming.HasStatusBadge);
        Assert.Equal("#25FFB300", itemUpcoming.BadgeBackground);
        Assert.Equal("#FFB300", itemUpcoming.BadgeForeground);

        var itemEmpty = new ScheduleClassItem
        {
            StatusBadge = ""
        };
        Assert.False(itemEmpty.HasStatusBadge);
    }

    [Fact]
    public void ViewModel_EmptyDay_UpdatesEmptyStateMessageWithDayName()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"schedule_{Guid.NewGuid():N}.json");
        try
        {
            var gaming = new FakeGamingModeService();
            var storage = new ScheduleStorageService(tempPath);
            var vm = new StudentScheduleWidgetViewModel(gaming, storage);

            vm.SelectedDay = DayOfWeek.Sunday;
            vm.RefreshView();

            Assert.True(vm.HasNoClasses);
            Assert.False(vm.HasClasses);
            Assert.Contains("không có tiết học", vm.EmptyStateMessage);

            vm.Dispose();
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }
}
