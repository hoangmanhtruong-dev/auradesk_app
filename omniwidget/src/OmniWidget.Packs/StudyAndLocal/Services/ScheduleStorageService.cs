using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using OmniWidget.Packs.StudyAndLocal.Models;

namespace OmniWidget.Packs.StudyAndLocal.Services;

public interface IScheduleStorageService
{
    List<ScheduleClassItem> LoadSchedule();
    void SaveSchedule(IEnumerable<ScheduleClassItem> items);
    string FilePath { get; }
    event EventHandler? DataChanged;
}

public class ScheduleStorageService : IScheduleStorageService
{
    private readonly string _filePath;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public string FilePath => _filePath;
    public event EventHandler? DataChanged;

    public ScheduleStorageService(string? customPath = null)
    {
        _filePath = customPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OmniWidget",
            "schedule.json");
    }

    public List<ScheduleClassItem> LoadSchedule()
    {
        try
        {
            if (File.Exists(_filePath))
            {
                string json = File.ReadAllText(_filePath);
                var items = JsonSerializer.Deserialize<List<ScheduleClassItem>>(json, JsonOptions);
                if (items != null)
                {
                    return items;
                }
            }
        }
        catch
        {
            // Tránh crash nếu file json hỏng
        }

        var defaultSchedule = CreateDefaultSchedule();
        SaveSchedule(defaultSchedule);
        return defaultSchedule;
    }

    public void SaveSchedule(IEnumerable<ScheduleClassItem> items)
    {
        try
        {
            string? dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonSerializer.Serialize(items, JsonOptions);
            File.WriteAllText(_filePath, json);
            DataChanged?.Invoke(this, EventArgs.Empty);
        }
        catch
        {
        }
    }

    public static List<ScheduleClassItem> CreateDefaultSchedule()
    {
        return new List<ScheduleClassItem>
        {
            // Thứ 2 (Monday)
            new() { DayOfWeek = DayOfWeek.Monday, SubjectName = "Lập trình .NET C#", Room = "B1-302", Lecturer = "TS. Nguyễn Văn A", StartTime = "07:30", EndTime = "09:30" },
            new() { DayOfWeek = DayOfWeek.Monday, SubjectName = "Cấu trúc Dữ liệu & Giải thuật", Room = "Lab 03", Lecturer = "ThS. Trần Thị B", StartTime = "09:45", EndTime = "11:45" },

            // Thứ 3 (Tuesday)
            new() { DayOfWeek = DayOfWeek.Tuesday, SubjectName = "Cơ sở Dữ liệu Phân tán", Room = "A2-205", Lecturer = "PGS. Lê Hoàng C", StartTime = "13:00", EndTime = "15:00" },
            new() { DayOfWeek = DayOfWeek.Tuesday, SubjectName = "Hệ Điều Hành & Linux", Room = "Lab 02", Lecturer = "TS. Vũ Đức D", StartTime = "15:15", EndTime = "17:15" },

            // Thứ 4 (Wednesday)
            new() { DayOfWeek = DayOfWeek.Wednesday, SubjectName = "Mạng Máy Tính & An Toàn", Room = "B2-101", Lecturer = "TS. Phạm Thanh E", StartTime = "07:30", EndTime = "09:30" },
            new() { DayOfWeek = DayOfWeek.Wednesday, SubjectName = "Trí Tuệ Nhân Tạo Ứng Dụng", Room = "Lab 01", Lecturer = "TS. Hoàng Quốc F", StartTime = "13:30", EndTime = "15:30" },

            // Thứ 5 (Thursday)
            new() { DayOfWeek = DayOfWeek.Thursday, SubjectName = "Kiến Trúc Phần Mềm Hiện Đại", Room = "A3-401", Lecturer = "ThS. Đỗ Minh G", StartTime = "09:45", EndTime = "11:45" },

            // Thứ 6 (Friday)
            new() { DayOfWeek = DayOfWeek.Friday, SubjectName = "Thực Tập Đồ Án Chuyên Ngành", Room = "Lab 05", Lecturer = "TS. Nguyễn Văn A", StartTime = "07:30", EndTime = "11:45" },

            // Thứ 7 (Saturday)
            new() { DayOfWeek = DayOfWeek.Saturday, SubjectName = "Kỹ Năng Mềm & Phỏng Vấn Doanh Nghiệp", Room = "Hội trường H1", Lecturer = "Chuyên gia Tech", StartTime = "08:30", EndTime = "10:30" }
        };
    }
}
