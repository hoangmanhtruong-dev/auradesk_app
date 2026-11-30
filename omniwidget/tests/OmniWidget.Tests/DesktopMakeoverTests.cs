using System;
using System.Collections.Generic;
using System.Linq;
using OmniWidget.App.Services;
using OmniWidget.Core.Models;
using OmniWidget.UI.Themes;
using Xunit;

namespace OmniWidget.Tests;

public class DesktopMakeoverTests
{
    private class FakeWindowManager : IWidgetWindowManager
    {
        public HashSet<string> OpenWidgets { get; } = new();
        public Dictionary<string, (double Left, double Top)> Positions { get; } = new();
        public bool AllGhostMode { get; set; }

        public event EventHandler? StateChanged;

        public bool IsWidgetOpen(string widgetId) => OpenWidgets.Contains(widgetId);
        public void ToggleWidget(string widgetId)
        {
            if (OpenWidgets.Contains(widgetId)) OpenWidgets.Remove(widgetId);
            else OpenWidgets.Add(widgetId);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ShowWidget(string widgetId)
        {
            OpenWidgets.Add(widgetId);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void HideWidget(string widgetId)
        {
            OpenWidgets.Remove(widgetId);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ToggleGhostMode(string widgetId) { }
        public void ToggleAllGhostMode() => AllGhostMode = !AllGhostMode;
        public bool IsGhostMode(string widgetId) => false;

        public void SetWidgetPosition(string widgetId, double left, double top)
        {
            Positions[widgetId] = (left, top);
        }

        public void HideAllWidgets()
        {
            OpenWidgets.Clear();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ShowAllWidgets()
        {
            OpenWidgets.Add("omniwidget.base.clock");
            OpenWidgets.Add("omniwidget.studylocal.lunarcalendar");
            OpenWidgets.Add("omniwidget.studylocal.deadline");
            OpenWidgets.Add("omniwidget.studylocal.schedule");
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ToggleAllWidgets()
        {
            if (OpenWidgets.Count > 0) HideAllWidgets();
            else ShowAllWidgets();
        }

        public bool AreAnyWidgetsOpen() => OpenWidgets.Count > 0;
        public IReadOnlyCollection<string> GetOpenWidgetIds() => OpenWidgets.ToList();
        public IEnumerable<WidgetPosition> GetOtherWidgetPositions(string currentWidgetId) => Enumerable.Empty<WidgetPosition>();
        public void RestoreVisibleWidgetsOnStartup() { }
    }

    [Fact]
    public void DesktopMakeoverService_Has3PredefinedPresets()
    {
        var winManager = new FakeWindowManager();
        var themeManager = new ThemeManager();
        var service = new DesktopMakeoverService(winManager, themeManager);

        Assert.Equal(3, service.Presets.Count);

        var p1 = service.GetPreset("student_corner");
        var p2 = service.GetPreset("office_minimalist");
        var p3 = service.GetPreset("cyberpunk_neon");

        Assert.NotNull(p1);
        Assert.Equal("Góc Học Tập Sinh Viên", p1.Title);
        Assert.Equal(ThemeType.FluentModern, p1.Theme);
        Assert.Equal(4, p1.IncludedWidgetIds.Count);

        Assert.NotNull(p2);
        Assert.Equal("Tối Giản Văn Phòng", p2.Title);
        Assert.Equal(ThemeType.MinimalistMono, p2.Theme);
        Assert.Equal(2, p2.IncludedWidgetIds.Count);

        Assert.NotNull(p3);
        Assert.Equal("Cyberpunk Gamer Setup", p3.Title);
        Assert.Equal(ThemeType.CyberpunkNeon, p3.Theme);
        Assert.Equal(3, p3.IncludedWidgetIds.Count);
    }

    [Fact]
    public void ApplyPreset_StudentCorner_SetsCorrectWidgetsPositionsAndTheme()
    {
        var winManager = new FakeWindowManager();
        var themeManager = new ThemeManager();
        var service = new DesktopMakeoverService(winManager, themeManager);

        bool success = service.ApplyPreset("student_corner", customScreenWidth: 1920, customScreenHeight: 1080);

        Assert.True(success);
        Assert.Equal(ThemeType.FluentModern, themeManager.CurrentTheme);

        // Đảm bảo mở đúng cả 4 widget
        Assert.True(winManager.IsWidgetOpen("omniwidget.base.clock"));
        Assert.True(winManager.IsWidgetOpen("omniwidget.studylocal.lunarcalendar"));
        Assert.True(winManager.IsWidgetOpen("omniwidget.studylocal.deadline"));
        Assert.True(winManager.IsWidgetOpen("omniwidget.studylocal.schedule"));

        // Kiểm tra tọa độ dàn trang bên mép phải (1920 - 380 = 1540)
        Assert.True(winManager.Positions.ContainsKey("omniwidget.base.clock"));
        var (clockX, clockY) = winManager.Positions["omniwidget.base.clock"];
        Assert.Equal(1540, clockX);
        Assert.Equal(50, clockY);

        var (deadlineX, _) = winManager.Positions["omniwidget.studylocal.deadline"];
        Assert.Equal(1724, deadlineX); // 1920 - 196 = 1724
    }

    [Fact]
    public void ApplyPreset_OfficeMinimalist_ClosesUnneededWidgetsAndSetsMonoTheme()
    {
        var winManager = new FakeWindowManager();
        winManager.ShowAllWidgets(); // Ban đầu mở cả 4 widget
        Assert.Equal(4, winManager.OpenWidgets.Count);

        var themeManager = new ThemeManager();
        var service = new DesktopMakeoverService(winManager, themeManager);

        bool success = service.ApplyPreset("office_minimalist", customScreenWidth: 1920, customScreenHeight: 1080);

        Assert.True(success);
        Assert.Equal(ThemeType.MinimalistMono, themeManager.CurrentTheme);

        // Chỉ giữ 2 widget: Clock & Deadline
        Assert.True(winManager.IsWidgetOpen("omniwidget.base.clock"));
        Assert.True(winManager.IsWidgetOpen("omniwidget.studylocal.deadline"));

        // 2 widget còn lại bị đóng
        Assert.False(winManager.IsWidgetOpen("omniwidget.studylocal.lunarcalendar"));
        Assert.False(winManager.IsWidgetOpen("omniwidget.studylocal.schedule"));
    }

    [Fact]
    public void ApplyPreset_Cyberpunk_SetsCyberThemeAndLeftCoordinates()
    {
        var winManager = new FakeWindowManager();
        var themeManager = new ThemeManager();
        var service = new DesktopMakeoverService(winManager, themeManager);

        bool success = service.ApplyPreset("cyberpunk_neon", customScreenWidth: 1920, customScreenHeight: 1080);

        Assert.True(success);
        Assert.Equal(ThemeType.CyberpunkNeon, themeManager.CurrentTheme);

        // Vị trí xếp dọc góc trái
        var (clockX, clockY) = winManager.Positions["omniwidget.base.clock"];
        Assert.Equal(50, clockX);
        Assert.Equal(50, clockY);

        var (schedX, schedY) = winManager.Positions["omniwidget.studylocal.schedule"];
        Assert.Equal(50, schedX);
        Assert.Equal(142, schedY);
    }
}
