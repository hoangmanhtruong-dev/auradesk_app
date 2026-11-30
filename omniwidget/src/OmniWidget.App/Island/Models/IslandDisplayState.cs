namespace OmniWidget.App.Island.Models;

/// <summary>
/// Các trạng thái hiển thị của Dynamic Island trên màn hình Windows 11.
/// </summary>
public enum IslandDisplayState
{
    /// <summary>
    /// Thu gọn dạng viên thuốc mini (180 x 36 DIPs)
    /// </summary>
    Compact,

    /// <summary>
    /// Mở rộng nhẹ khi di chuột hover (206 x 42 DIPs)
    /// </summary>
    Hover,

    /// <summary>
    /// Mở rộng dạng card đa năng (380 x 160 DIPs)
    /// </summary>
    Expanded,

    /// <summary>
    /// Tách đôi 2 bên hiển thị song song 2 activity (tổng rộng 432 x 160 DIPs)
    /// </summary>
    Split
}
