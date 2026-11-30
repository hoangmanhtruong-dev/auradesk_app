using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using OmniWidget.Packs.StudyAndLocal.Models;

namespace OmniWidget.Packs.StudyAndLocal.Services;

public interface IDeadlineStorageService
{
    List<DeadlineItem> LoadDeadlines();
    void SaveDeadlines(IEnumerable<DeadlineItem> deadlines);
    string FilePath { get; }
    event EventHandler? DataChanged;
}

public class DeadlineStorageService : IDeadlineStorageService
{
    private readonly string _filePath;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public string FilePath => _filePath;
    public event EventHandler? DataChanged;

    public DeadlineStorageService(string? customPath = null)
    {
        _filePath = customPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OmniWidget",
            "deadlines.json");
    }

    public List<DeadlineItem> LoadDeadlines()
    {
        try
        {
            if (File.Exists(_filePath))
            {
                string json = File.ReadAllText(_filePath);
                var items = JsonSerializer.Deserialize<List<DeadlineItem>>(json, JsonOptions);
                if (items != null)
                {
                    return items;
                }
            }
        }
        catch
        {
            // Nếu file lỗi hoặc hỏng, khởi tạo lại dữ liệu mặc định
        }

        var defaultDeadlines = CreateDefaultDeadlines();
        SaveDeadlines(defaultDeadlines);
        return defaultDeadlines;
    }

    public void SaveDeadlines(IEnumerable<DeadlineItem> deadlines)
    {
        try
        {
            string? dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonSerializer.Serialize(deadlines, JsonOptions);
            File.WriteAllText(_filePath, json);
            DataChanged?.Invoke(this, EventArgs.Empty);
        }
        catch
        {
            // Tránh crash ứng dụng nếu gặp lỗi ghi ổ đĩa
        }
    }

    private static List<DeadlineItem> CreateDefaultDeadlines()
    {
        var now = DateTime.Now;
        return new List<DeadlineItem>
        {
            new()
            {
                Title = "Nộp Báo Cáo Đồ Án Cuối Kỳ",
                Subject = "Công nghệ Phần mềm",
                DueDate = now.AddDays(4).Date.AddHours(23).AddMinutes(59),
                CreatedDate = now.AddDays(-6)
            },
            new()
            {
                Title = "Tiểu Luận Triết Học",
                Subject = "Triết học Mác - Lênin",
                DueDate = now.AddHours(16),
                CreatedDate = now.AddDays(-3)
            },
            new()
            {
                Title = "Thi Kết Thúc Học Phần",
                Subject = "Lập trình .NET & C#",
                DueDate = now.AddDays(12).Date.AddHours(9),
                CreatedDate = now.AddDays(-2)
            }
        };
    }
}
