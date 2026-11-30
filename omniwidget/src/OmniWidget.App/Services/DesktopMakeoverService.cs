using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using OmniWidget.UI.Themes;

namespace OmniWidget.App.Services;

public record PresetWidgetPlacement(
    string WidgetId,
    Func<double, double, (double Left, double Top)> PositionCalculator
);

public record DesktopPreset(
    string Id,
    string Title,
    string Tagline,
    string Description,
    ThemeType Theme,
    IReadOnlyList<string> IncludedWidgetIds,
    IReadOnlyList<PresetWidgetPlacement> Placements,
    string AccentColorHex,
    string Icon
);

public interface IDesktopMakeoverService
{
    IReadOnlyList<DesktopPreset> Presets { get; }
    DesktopPreset? GetPreset(string id);
    bool ApplyPreset(string presetId, double? customScreenWidth = null, double? customScreenHeight = null);
    event EventHandler<DesktopPreset>? PresetApplied;
}

public class DesktopMakeoverService : IDesktopMakeoverService
{
    private readonly IWidgetWindowManager _windowManager;
    private readonly IThemeManager? _themeManager;
    private readonly List<DesktopPreset> _presets;

    public IReadOnlyList<DesktopPreset> Presets => _presets;
    public event EventHandler<DesktopPreset>? PresetApplied;

    public DesktopMakeoverService(
        IWidgetWindowManager windowManager,
        IThemeManager? themeManager = null)
    {
        _windowManager = windowManager;
        _themeManager = themeManager;
        _presets = InitializePresets();
    }

    private static List<DesktopPreset> InitializePresets()
    {
        return new List<DesktopPreset>
        {
            // Preset 1: Góc Học Tập Sinh Viên (Fluent Modern)
            new(
                Id: "student_corner",
                Title: "Góc Học Tập Sinh Viên",
                Tagline: "Trọn bộ 4 tiện ích học tập & theo dõi thời gian chuẩn Windows 11",
                Description: "Dàn trang thông minh gọn gàng bên mép phải màn hình: Đồng hồ số, Đếm ngược Deadline, Lịch Âm Việt Nam và Thời khóa biểu hôm nay.",
                Theme: ThemeType.FluentModern,
                IncludedWidgetIds: new[]
                {
                    "omniwidget.base.clock",
                    "omniwidget.studylocal.deadline",
                    "omniwidget.studylocal.lunarcalendar",
                    "omniwidget.studylocal.schedule"
                },
                Placements: new List<PresetWidgetPlacement>
                {
                    new("omniwidget.base.clock", (w, _) => (Math.Max(40, w - 380), 50)),
                    new("omniwidget.studylocal.deadline", (w, _) => (Math.Max(40, w - 196), 50)),
                    new("omniwidget.studylocal.lunarcalendar", (w, _) => (Math.Max(40, w - 380), 142)),
                    new("omniwidget.studylocal.schedule", (w, _) => (Math.Max(40, w - 380), 326))
                },
                AccentColorHex: "#0078D4",
                Icon: "🎓"
            ),

            // Preset 2: Tối Giản Văn Phòng (Minimalist Mono)
            new(
                Id: "office_minimalist",
                Title: "Tối Giản Văn Phòng",
                Tagline: "Đơn sắc Monochrome tinh gọn, tập trung cao độ khi làm việc",
                Description: "Chỉ hiển thị Đồng hồ số và Hạn chót nhiệm vụ quan trọng ở góc trên màn hình, không gây xao nhãng không gian làm việc chuyên nghiệp.",
                Theme: ThemeType.MinimalistMono,
                IncludedWidgetIds: new[]
                {
                    "omniwidget.base.clock",
                    "omniwidget.studylocal.deadline"
                },
                Placements: new List<PresetWidgetPlacement>
                {
                    new("omniwidget.base.clock", (w, _) => (Math.Max(40, w - 212), 50)),
                    new("omniwidget.studylocal.deadline", (w, _) => (Math.Max(40, w - 212), 142))
                },
                AccentColorHex: "#A0A0A0",
                Icon: "💼"
            ),

            // Preset 3: Cyberpunk Setup (Cyberpunk Neon)
            new(
                Id: "cyberpunk_neon",
                Title: "Cyberpunk Gamer Setup",
                Tagline: "Ánh sáng Neon Cyan/Pink huyền ảo, phong cách HUD viễn tưởng",
                Description: "Bố trí công nghệ viễn tưởng dọc cạnh trái màn hình với hiệu ứng phát sáng Neon rực rỡ, tôn vinh góc máy chiến game và lập trình đỉnh cao.",
                Theme: ThemeType.CyberpunkNeon,
                IncludedWidgetIds: new[]
                {
                    "omniwidget.base.clock",
                    "omniwidget.studylocal.deadline",
                    "omniwidget.studylocal.schedule"
                },
                Placements: new List<PresetWidgetPlacement>
                {
                    new("omniwidget.base.clock", (_, _) => (50, 50)),
                    new("omniwidget.studylocal.deadline", (_, _) => (234, 50)),
                    new("omniwidget.studylocal.schedule", (_, _) => (50, 142))
                },
                AccentColorHex: "#00E5FF",
                Icon: "⚡"
            )
        };
    }

    public DesktopPreset? GetPreset(string id)
    {
        return _presets.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    public bool ApplyPreset(string presetId, double? customScreenWidth = null, double? customScreenHeight = null)
    {
        var preset = GetPreset(presetId);
        if (preset == null) return false;

        double screenWidth = customScreenWidth ?? GetPrimaryScreenWidth();
        double screenHeight = customScreenHeight ?? GetPrimaryScreenHeight();

        // 1. Tắt các widget không nằm trong preset
        var allKnown = new[]
        {
            "omniwidget.base.clock",
            "omniwidget.studylocal.lunarcalendar",
            "omniwidget.studylocal.deadline",
            "omniwidget.studylocal.schedule"
        };

        foreach (var id in allKnown)
        {
            if (!preset.IncludedWidgetIds.Contains(id))
            {
                _windowManager.HideWidget(id);
            }
        }

        // 2. Dàn trang và mở đúng vị trí các widget của preset
        foreach (var placement in preset.Placements)
        {
            var (left, top) = placement.PositionCalculator(screenWidth, screenHeight);
            _windowManager.SetWidgetPosition(placement.WidgetId, left, top);
            _windowManager.ShowWidget(placement.WidgetId);
        }

        // 3. Đổi Theme toàn cục
        if (_themeManager != null)
        {
            _themeManager.CurrentTheme = preset.Theme;
        }

        PresetApplied?.Invoke(this, preset);
        return true;
    }

    private static double GetPrimaryScreenWidth()
    {
        try
        {
            if (SystemParameters.WorkArea.Width > 0)
            {
                return SystemParameters.WorkArea.Width;
            }
        }
        catch { }
        return 1920;
    }

    private static double GetPrimaryScreenHeight()
    {
        try
        {
            if (SystemParameters.WorkArea.Height > 0)
            {
                return SystemParameters.WorkArea.Height;
            }
        }
        catch { }
        return 1080;
    }
}
