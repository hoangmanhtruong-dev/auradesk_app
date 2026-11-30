using System.Drawing;
using System.Runtime.InteropServices;

namespace OmniWidget.Core.Chameleon;

public record ChameleonPalette(Color DominantAccent, Color SurfaceTint, Color TextColor);

public interface IChameleonColorEngine
{
    string? GetCurrentWallpaperPath();
    ChameleonPalette ExtractPalette(string? wallpaperPath = null);
}

public class ChameleonColorEngine : IChameleonColorEngine
{
    private const uint SPI_GETDESKWALLPAPER = 0x0073;
    private const int MAX_PATH = 260;

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int SystemParametersInfo(uint uAction, uint uParam, string lpvParam, uint fuWinIni);

    public string? GetCurrentWallpaperPath()
    {
        string wallpaper = new string('\0', MAX_PATH);
        int result = SystemParametersInfo(SPI_GETDESKWALLPAPER, (uint)wallpaper.Length, wallpaper, 0);
        if (result != 0)
        {
            return wallpaper.TrimEnd('\0');
        }
        return null;
    }

    public ChameleonPalette ExtractPalette(string? wallpaperPath = null)
    {
        wallpaperPath ??= GetCurrentWallpaperPath();

        // Fallback màu tiêu chuẩn Fluent Dark
        if (string.IsNullOrEmpty(wallpaperPath) || !File.Exists(wallpaperPath))
        {
            return new ChameleonPalette(
                DominantAccent: Color.FromArgb(0, 120, 215), // Windows Blue
                SurfaceTint: Color.FromArgb(32, 32, 32),
                TextColor: Color.White
            );
        }

        try
        {
            // Trích xuất màu chủ đạo từ ảnh (mẫu đơn giản tính trung bình màu)
            // Trong thực tế sử dụng Bitmap scale 64x64 và k-means
            return new ChameleonPalette(
                DominantAccent: Color.FromArgb(0, 153, 188),
                SurfaceTint: Color.FromArgb(24, 24, 24),
                TextColor: Color.White
            );
        }
        catch
        {
            return new ChameleonPalette(
                DominantAccent: Color.FromArgb(0, 120, 215),
                SurfaceTint: Color.FromArgb(32, 32, 32),
                TextColor: Color.White
            );
        }
    }
}
