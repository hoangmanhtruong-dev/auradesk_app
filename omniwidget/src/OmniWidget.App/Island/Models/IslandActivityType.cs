namespace OmniWidget.App.Island.Models;

/// <summary>
/// Các hoạt động / ngữ cảnh widget được Dynamic Island quản lý và hiển thị.
/// </summary>
public enum IslandActivityType
{
    /// <summary>
    /// Không có hoạt động cụ thể (chế độ chờ / đồng hồ)
    /// </summary>
    None,

    /// <summary>
    /// Phát nhạc / media player
    /// </summary>
    Media,

    /// <summary>
    /// Đồng hồ đếm ngược Pomodoro tập trung làm việc
    /// </summary>
    Pomodoro,

    /// <summary>
    /// Lịch học, đếm ngược tiết học & Lịch Âm Việt Nam
    /// </summary>
    StudyLocal,

    /// <summary>
    /// Giám sát phần cứng PC (CPU, GPU, RAM)
    /// </summary>
    PCMaster,

    /// <summary>
    /// Bảng giá tài chính, chứng khoán & tiền số
    /// </summary>
    Finance
}
