using System.Drawing;
using CommunityToolkit.Mvvm.ComponentModel;
using OmniWidget.Core.Chameleon;

namespace OmniWidget.UI.Themes;

public enum ThemeType
{
    FluentModern,   // Kính mờ Acrylic, bo góc 12px, Segoe UI Variable
    MinimalistMono, // Trắng đen đơn sắc, viền mỏng, không bóng đổ
    RetroPixel,     // Phong cách 8-bit Pixel Art, bo góc 0px
    CyberpunkNeon   // Viền phát sáng Neon, nền tối sâu
}

public record ThemeColors(
    Color BackgroundTint,
    Color BorderColor,
    Color TextPrimary,
    Color TextSecondary,
    Color AccentColor,
    double CornerRadiusDip,
    double BorderThicknessDip,
    double BackgroundOpacity
);

public interface IThemeManager
{
    ThemeType CurrentTheme { get; set; }
    ThemeColors GetCurrentColors();
    void ApplyChameleonAccent(ChameleonPalette palette);
    event EventHandler? ThemeChanged;
}

public class ThemeManager : ObservableObject, IThemeManager
{
    private ThemeType _currentTheme = ThemeType.FluentModern;
    private Color? _customAccentColor;

    public ThemeType CurrentTheme
    {
        get => _currentTheme;
        set
        {
            if (SetProperty(ref _currentTheme, value))
            {
                ThemeChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public event EventHandler? ThemeChanged;

    public void ApplyChameleonAccent(ChameleonPalette palette)
    {
        _customAccentColor = palette.DominantAccent;
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    public ThemeColors GetCurrentColors() => CurrentTheme switch
    {
        ThemeType.FluentModern => new ThemeColors(
            BackgroundTint: Color.FromArgb(32, 32, 32),
            BorderColor: Color.FromArgb(40, 255, 255, 255),
            TextPrimary: Color.White,
            TextSecondary: Color.FromArgb(180, 180, 180),
            AccentColor: _customAccentColor ?? Color.FromArgb(0, 120, 215),
            CornerRadiusDip: 12.0,
            BorderThicknessDip: 1.0,
            BackgroundOpacity: 0.65
        ),
        ThemeType.MinimalistMono => new ThemeColors(
            BackgroundTint: Color.FromArgb(18, 18, 18),
            BorderColor: Color.FromArgb(80, 80, 80),
            TextPrimary: Color.FromArgb(240, 240, 240),
            TextSecondary: Color.FromArgb(140, 140, 140),
            AccentColor: Color.White,
            CornerRadiusDip: 6.0,
            BorderThicknessDip: 1.0,
            BackgroundOpacity: 0.90
        ),
        ThemeType.RetroPixel => new ThemeColors(
            BackgroundTint: Color.FromArgb(43, 30, 22),
            BorderColor: Color.FromArgb(220, 190, 140),
            TextPrimary: Color.FromArgb(255, 245, 215),
            TextSecondary: Color.FromArgb(200, 180, 150),
            AccentColor: Color.FromArgb(255, 140, 0),
            CornerRadiusDip: 0.0,
            BorderThicknessDip: 2.0,
            BackgroundOpacity: 0.95
        ),
        ThemeType.CyberpunkNeon => new ThemeColors(
            BackgroundTint: Color.FromArgb(10, 10, 20),
            BorderColor: Color.FromArgb(0, 255, 255), // Cyan Glow
            TextPrimary: Color.FromArgb(0, 255, 255),
            TextSecondary: Color.FromArgb(255, 0, 128),
            AccentColor: Color.FromArgb(255, 0, 128),
            CornerRadiusDip: 4.0,
            BorderThicknessDip: 1.5,
            BackgroundOpacity: 0.85
        ),
        _ => GetCurrentColors()
    };
}
