using System;
using System.IO;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.Packs.StudyAndLocal.Models;
using OmniWidget.Packs.StudyAndLocal.Services;
using OmniWidget.Packs.StudyAndLocal.ViewModels;
using Xunit;

namespace OmniWidget.Tests;

public class DeadlineCountdownTests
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
    public void GetUrgency_RemainingGreaterThan7Days_ReturnsSafeGreen()
    {
        var remaining = TimeSpan.FromDays(8);
        var urgency = DeadlineItem.GetUrgency(remaining);
        var (label, color, bg) = DeadlineItem.GetUrgencyVisuals(urgency);

        Assert.Equal(DeadlineUrgency.Safe, urgency);
        Assert.Equal("An toàn", label);
        Assert.Equal("#00E676", color);
    }

    [Theory]
    [InlineData(2.0)]
    [InlineData(4.5)]
    [InlineData(7.0)]
    public void GetUrgency_RemainingBetween2And7Days_ReturnsWarningOrange(double days)
    {
        var remaining = TimeSpan.FromDays(days);
        var urgency = DeadlineItem.GetUrgency(remaining);
        var (label, color, bg) = DeadlineItem.GetUrgencyVisuals(urgency);

        Assert.Equal(DeadlineUrgency.Warning, urgency);
        Assert.Equal("Cảnh báo", label);
        Assert.Equal("#FFB300", color);
    }

    [Theory]
    [InlineData(0.5)]  // 30 phút
    [InlineData(6.0)]  // 6 giờ
    [InlineData(23.5)] // 23.5 giờ
    public void GetUrgency_RemainingLessThan24Hours_ReturnsUrgentRed(double hours)
    {
        var remaining = TimeSpan.FromHours(hours);
        var urgency = DeadlineItem.GetUrgency(remaining);
        var (label, color, bg) = DeadlineItem.GetUrgencyVisuals(urgency);

        Assert.Equal(DeadlineUrgency.Urgent, urgency);
        Assert.Equal("Khẩn cấp", label);
        Assert.Equal("#FF1744", color);
    }

    [Fact]
    public void GetUrgency_RemainingNegative_ReturnsOverdue()
    {
        var remaining = TimeSpan.FromMinutes(-15);
        var urgency = DeadlineItem.GetUrgency(remaining);
        var (label, color, bg) = DeadlineItem.GetUrgencyVisuals(urgency);

        Assert.Equal(DeadlineUrgency.Overdue, urgency);
        Assert.Equal("Quá hạn", label);
        Assert.Equal("#E53935", color);
    }

    [Fact]
    public void DeadlineStorageService_SaveAndLoad_MaintainsDataIntegrity()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"deadlines_{Guid.NewGuid():N}.json");
        try
        {
            var service = new DeadlineStorageService(tempPath);
            var initial = service.LoadDeadlines();
            Assert.NotEmpty(initial);

            // Thêm item mới
            var customItem = new DeadlineItem
            {
                Title = "Bài Tập Lớn Kiểm Thử Phần Mềm",
                Subject = "QA & Testing",
                DueDate = DateTime.Now.AddDays(5)
            };
            initial.Add(customItem);
            service.SaveDeadlines(initial);

            // Đọc lại từ file
            var reloaded = service.LoadDeadlines();
            Assert.Contains(reloaded, d => d.Title == "Bài Tập Lớn Kiểm Thử Phần Mềm");
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Fact]
    public void ViewModel_NavigationAndAddDelete_OperatesProperly()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"deadlines_{Guid.NewGuid():N}.json");
        try
        {
            var gaming = new FakeGamingModeService();
            var storage = new DeadlineStorageService(tempPath);
            var vm = new DeadlineCountdownWidgetViewModel(gaming, storage);

            Assert.NotEmpty(vm.Deadlines);
            int originalCount = vm.Deadlines.Count;

            // Next & Prev
            vm.NextDeadline();
            Assert.Equal(1, vm.CurrentIndex);
            vm.PreviousDeadline();
            Assert.Equal(0, vm.CurrentIndex);

            // Add new
            vm.NewTitle = "Deadline Mới 123";
            vm.NewSubject = "Môn Học Test";
            vm.NewDaysOffset = 2;
            vm.AddQuickDeadline();

            Assert.Equal(originalCount + 1, vm.Deadlines.Count);
            Assert.Contains(vm.Deadlines, d => d.Title == "Deadline Mới 123");

            // Delete
            vm.DeleteCurrentDeadline();
            Assert.Equal(originalCount, vm.Deadlines.Count);

            // Gaming mode freeze / unfreeze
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
    public void ViewModel_ToggleAddModeAndDaysPreset_OperatesCorrectly()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"deadlines_{Guid.NewGuid():N}.json");
        try
        {
            var gaming = new FakeGamingModeService();
            var storage = new DeadlineStorageService(tempPath);
            var vm = new DeadlineCountdownWidgetViewModel(gaming, storage);

            Assert.False(vm.IsAddMode);
            Assert.True(vm.IsNormalMode);

            vm.ToggleAddMode();
            Assert.True(vm.IsAddMode);
            Assert.False(vm.IsNormalMode);

            vm.SetDaysOffset(7);
            Assert.Equal(7, vm.NewDaysOffset);

            vm.SetDaysOffset("1");
            Assert.Equal(1, vm.NewDaysOffset);

            vm.CancelAddMode();
            Assert.False(vm.IsAddMode);
            Assert.True(vm.IsNormalMode);

            vm.Dispose();
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Fact]
    public void ViewModel_EmptyDeadlines_HandledGracefullyWithoutCrashing()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"deadlines_{Guid.NewGuid():N}.json");
        try
        {
            var gaming = new FakeGamingModeService();
            var storage = new DeadlineStorageService(tempPath);
            var vm = new DeadlineCountdownWidgetViewModel(gaming, storage);

            vm.Deadlines.Clear();
            vm.DeleteCurrentDeadline(); // Không được ném ngoại lệ khi rỗng

            Assert.Equal("0/0", vm.CounterText);
            Assert.Equal("Chưa có deadline", vm.Title);
            Assert.Null(vm.CurrentDeadline);

            vm.Dispose();
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }
}
