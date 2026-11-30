using OmniWidget.App.Island.Models;

namespace OmniWidget.App.Island.Windowing;

/// <summary>
/// Tính toán vùng nhận tương tác (hit-test geometry) độc lập của Dynamic Island trên Windows 11 theo đơn vị DIPs.
/// Dynamic Island sử dụng cửa sổ host cố định (Fixed Host: 432x160 DIPs).
/// Hỗ trợ xử lý xuyên chuột (click-through / HTTRANSPARENT) cho các vùng trong suốt xung quanh các bề mặt được căn top-center,
/// cũng như trong Split Mode khi hiển thị bề mặt chính và bong bóng phụ tách rời nhau.
/// </summary>
public static class IslandHitTestGeometry
{
    // Kích thước chuẩn của Fixed Host Window: 432 x 160 DIPs
    public const double HostWidth = 432.0;
    public const double HostHeight = 160.0;

    // Compact Mode (180 x 36 DIPs căn top-center):
    // Left = (432 - 180) / 2 = 126, Right = 126 + 180 = 306, Top = 0, Bottom = 36.
    public const double CompactLeft = 126.0;
    public const double CompactRight = 306.0;
    public const double CompactTop = 0.0;
    public const double CompactBottom = 36.0;

    // Hover Mode (206 x 42 DIPs căn top-center):
    // Left = (432 - 206) / 2 = 113, Right = 113 + 206 = 319, Top = 0, Bottom = 42.
    public const double HoverLeft = 113.0;
    public const double HoverRight = 319.0;
    public const double HoverTop = 0.0;
    public const double HoverBottom = 42.0;

    // Expanded Mode (380 x 160 DIPs căn top-center):
    // Left = (432 - 380) / 2 = 26, Right = 26 + 380 = 406, Top = 0, Bottom = 160.
    public const double ExpandedLeft = 26.0;
    public const double ExpandedRight = 406.0;
    public const double ExpandedTop = 0.0;
    public const double ExpandedBottom = 160.0;

    // Tọa độ và kích thước trong Split Mode:
    // 1. Bề mặt chính (Main Surface): [0, 360) theo chiều ngang X, [0, 160) theo chiều dọc Y.
    // 2. Khoảng trống ngăn cách (Gap): [360, 372) theo chiều ngang X (chiều rộng 12 DIPs) -> Không nhận tương tác (false).
    // 3. Bong bóng phụ tách rời (Detached Bubble): [372, 432) theo chiều ngang X (chiều rộng 60 DIPs), [0, 60) theo chiều dọc Y (chiều cao 60 DIPs).
    // 4. Toàn bộ vùng bên dưới bong bóng: X thuộc [372, 432) và Y >= 60 -> Trong suốt, không nhận tương tác (false).
    public const double SplitMainLeft = 0.0;
    public const double SplitMainWidth = 360.0;
    public const double SplitMainHeight = 160.0;

    public const double SplitBubbleLeft = 372.0;
    public const double SplitBubbleRight = 432.0;
    public const double SplitBubbleTop = 0.0;
    public const double SplitBubbleBottom = 60.0;

    /// <summary>
    /// Kiểm tra xem điểm tọa độ (x, y) có nằm trong vùng tương tác của Dynamic Island hay không.
    /// Quy tắc biên nửa mở: [Left, Right) x [Top, Bottom). Cạnh dưới và cạnh phải chính xác không thuộc vùng tương tác.
    /// </summary>
    /// <param name="state">Trạng thái hiển thị hiện tại của Dynamic Island.</param>
    /// <param name="x">Tọa độ X tính bằng DIPs tương đối so với cửa sổ Dynamic Island.</param>
    /// <param name="y">Tọa độ Y tính bằng DIPs tương đối so với cửa sổ Dynamic Island.</param>
    /// <param name="actualWidth">Chiều rộng thực tế của cửa sổ tính bằng DIPs (thường là 432).</param>
    /// <param name="actualHeight">Chiều cao thực tế của cửa sổ tính bằng DIPs (thường là 160).</param>
    /// <returns>True nếu điểm thuộc vùng tương tác (nhận chuột), False nếu điểm nằm ngoài hoặc thuộc vùng trong suốt (click xuyên qua).</returns>
    public static bool IsInteractivePoint(IslandDisplayState state, double x, double y, double actualWidth, double actualHeight)
    {
        // 1. Kiểm tra tính hợp lệ của kích thước cửa sổ
        if (double.IsNaN(actualWidth) || double.IsInfinity(actualWidth) || actualWidth <= 0.0 ||
            double.IsNaN(actualHeight) || double.IsInfinity(actualHeight) || actualHeight <= 0.0)
        {
            return false;
        }

        // 2. Kiểm tra tính hợp lệ của tọa độ điểm (NaN, vô cực, số âm, hoặc nằm ngoài kích thước thực tế của cửa sổ)
        // Lưu ý: Biên phải và biên dưới chính xác không nằm trong vùng tương tác [0, actualWidth) x [0, actualHeight)
        if (double.IsNaN(x) || double.IsInfinity(x) || x < 0.0 || x >= actualWidth ||
            double.IsNaN(y) || double.IsInfinity(y) || y < 0.0 || y >= actualHeight)
        {
            return false;
        }

        // 3. Xử lý theo từng trạng thái hiển thị trên Fixed Host Window
        switch (state)
        {
            case IslandDisplayState.Compact:
                // Compact interactive x [126, 306), y [0, 36)
                return x >= CompactLeft && x < CompactRight && y >= CompactTop && y < CompactBottom;

            case IslandDisplayState.Hover:
                // Hover interactive x [113, 319), y [0, 42)
                return x >= HoverLeft && x < HoverRight && y >= HoverTop && y < HoverBottom;

            case IslandDisplayState.Expanded:
                // Expanded interactive x [26, 406), y [0, 160)
                return x >= ExpandedLeft && x < ExpandedRight && y >= ExpandedTop && y < ExpandedBottom;

            case IslandDisplayState.Split:
                // Split main x [0, 360), y [0, 160)
                if (x >= SplitMainLeft && x < SplitMainWidth && y >= 0.0 && y < SplitMainHeight)
                {
                    return true;
                }

                // Bong bóng tách rời: bubble x [372, 432), y [0, 60)
                // Khoảng cách 12-DIP gap [360, 372) và toàn bộ vùng bên dưới bong bóng (y >= 60) trả về false.
                if (x >= SplitBubbleLeft && x < SplitBubbleRight && y >= SplitBubbleTop && y < SplitBubbleBottom)
                {
                    return true;
                }

                return false;

            default:
                return false;
        }
    }
}
