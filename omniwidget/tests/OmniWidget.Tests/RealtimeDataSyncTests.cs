using System;
using System.IO;
using System.Linq;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.Packs.StudyAndLocal.Models;
using OmniWidget.Packs.StudyAndLocal.Services;
using OmniWidget.Packs.StudyAndLocal.ViewModels;
using Xunit;

namespace OmniWidget.Tests;

public class RealtimeDataSyncTests
{
    private class FakeGamingModeService : IGamingModeService
    {
        public bool IsFullscreenAppActive { get; set; }
        public event EventHandler<GamingModeEventArgs>? StateChanged { add { } remove { } }

        public void StartMonitoring() { }
        public void StopMonitoring() { }
        public void Dispose() { }
    }

    [Fact]
    public void DeadlineStorage_SaveDeadlines_FiresDataChangedEvent()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"deadlines_sync_{Guid.NewGuid():N}.json");
        try
        {
            var storage = new DeadlineStorageService(tempPath);
            bool eventFired = false;
            storage.DataChanged += (_, _) => eventFired = true;

            var list = storage.LoadDeadlines();
            list.Add(new DeadlineItem
            {
                Title = "Bài Test Real-time Sync",
                Subject = "Kiểm thử phần mềm",
                DueDate = DateTime.Now.AddDays(2)
            });

            storage.SaveDeadlines(list);

            Assert.True(eventFired);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Fact]
    public void DeadlineViewModel_ReceivesRealtimeUpdate_WhenStorageSaves()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"deadlines_vm_sync_{Guid.NewGuid():N}.json");
        try
        {
            var storage = new DeadlineStorageService(tempPath);
            var gaming = new FakeGamingModeService();
            var vm = new DeadlineCountdownWidgetViewModel(gaming, storage);

            int initialCount = vm.Deadlines.Count;

            // Hành động từ Dashboard hoặc service khác: lưu 1 deadline mới
            var updatedList = storage.LoadDeadlines();
            var newDeadline = new DeadlineItem
            {
                Title = "Deadline Đồng Bộ Ngay Lập Tức",
                Subject = "Đồ Án Tốt Nghiệp",
                DueDate = DateTime.Now.AddHours(2)
            };
            updatedList.Add(newDeadline);
            storage.SaveDeadlines(updatedList);

            // ViewModel ngoài desktop tự động cập nhật số lượng và nhận deadline mới
            Assert.Equal(initialCount + 1, vm.Deadlines.Count);
            Assert.Contains(vm.Deadlines, d => d.Title == "Deadline Đồng Bộ Ngay Lập Tức");

            vm.Dispose();
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Fact]
    public void ScheduleStorage_SaveSchedule_FiresDataChangedEvent()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"schedule_sync_{Guid.NewGuid():N}.json");
        try
        {
            var storage = new ScheduleStorageService(tempPath);
            bool eventFired = false;
            storage.DataChanged += (_, _) => eventFired = true;

            var list = storage.LoadSchedule();
            list.Add(new ScheduleClassItem
            {
                DayOfWeek = DayOfWeek.Monday,
                SubjectName = "Môn Học Mới Real-Time",
                Room = "A101",
                StartTime = "08:00",
                EndTime = "10:00"
            });

            storage.SaveSchedule(list);

            Assert.True(eventFired);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Fact]
    public void ScheduleViewModel_ReceivesRealtimeUpdate_WhenStorageSaves()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"schedule_vm_sync_{Guid.NewGuid():N}.json");
        try
        {
            var storage = new ScheduleStorageService(tempPath);
            var gaming = new FakeGamingModeService();
            var vm = new StudentScheduleWidgetViewModel(gaming, storage);
            vm.SelectedDay = DayOfWeek.Sunday;
            vm.RefreshView();

            int initialSundayClasses = vm.DayClasses.Count;

            // Thêm 1 ca học vào Chủ Nhật từ Dashboard
            var list = storage.LoadSchedule();
            list.Add(new ScheduleClassItem
            {
                DayOfWeek = DayOfWeek.Sunday,
                SubjectName = "Ôn Tập Kiến Trúc Hệ Thống",
                Room = "Lab AI",
                Lecturer = "PGS. TS. Trần Văn B",
                StartTime = "14:00",
                EndTime = "16:00"
            });
            storage.SaveSchedule(list);

            // ViewModel ngoài Desktop tự động reload dữ liệu mới
            Assert.Equal(initialSundayClasses + 1, vm.DayClasses.Count);
            Assert.Contains(vm.DayClasses, c => c.SubjectName == "Ôn Tập Kiến Trúc Hệ Thống");

            vm.Dispose();
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }
}
