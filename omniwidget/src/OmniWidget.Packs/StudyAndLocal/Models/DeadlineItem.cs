using System;

namespace OmniWidget.Packs.StudyAndLocal.Models;

public enum DeadlineUrgency
{
    Safe,       // > 7 ngày (Xanh)
    Warning,    // 2 - 7 ngày (Vàng cam)
    Urgent,     // < 24 giờ (Đỏ rực)
    Overdue     // Đã quá hạn (Đỏ thẫm)
}

public class DeadlineItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Title { get; set; } = "";
    public string Subject { get; set; } = "";
    public DateTime DueDate { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.Now;
    public bool IsCompleted { get; set; }

    public static DeadlineUrgency GetUrgency(TimeSpan remaining)
    {
        if (remaining.TotalSeconds <= 0)
        {
            return DeadlineUrgency.Overdue;
        }

        if (remaining.TotalHours < 24.0)
        {
            return DeadlineUrgency.Urgent;
        }

        if (remaining.TotalDays <= 7.0)
        {
            return DeadlineUrgency.Warning;
        }

        return DeadlineUrgency.Safe;
    }

    public static (string Label, string ColorHex, string BgHex) GetUrgencyVisuals(DeadlineUrgency urgency) => urgency switch
    {
        DeadlineUrgency.Safe => ("An toàn", "#00E676", "#1F00E676"),
        DeadlineUrgency.Warning => ("Cảnh báo", "#FFB300", "#25FFB300"),
        DeadlineUrgency.Urgent => ("Khẩn cấp", "#FF1744", "#25FF1744"),
        DeadlineUrgency.Overdue => ("Quá hạn", "#E53935", "#25E53935"),
        _ => ("An toàn", "#00E676", "#1F00E676")
    };
}
