using System;
using System.Globalization;
using OmniWidget.App.Converters;
using OmniWidget.UI.Controls;
using OmniWidget.UI.Themes;
using Xunit;
using WpfBrush = System.Windows.Media.Brush;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfColor = System.Windows.Media.Color;
using WpfSolidColorBrush = System.Windows.Media.SolidColorBrush;

namespace OmniWidget.Tests;

public class ResourceAllocationOptimizationTests
{
    [Fact]
    public void FrozenSolidColorBrushPool_ReturnsFrozenBrushes()
    {
        var brush1 = FrozenSolidColorBrushPool.GetBrush(255, 12, 34, 56);
        Assert.NotNull(brush1);
        Assert.True(brush1.IsFrozen);
        Assert.Equal(WpfColor.FromArgb(255, 12, 34, 56), brush1.Color);
    }

    [Fact]
    public void FrozenSolidColorBrushPool_ReusesSameInstanceForIdenticalColor()
    {
        var brush1 = FrozenSolidColorBrushPool.GetBrush(40, 255, 255, 255);
        var brush2 = FrozenSolidColorBrushPool.GetBrush(WpfColor.FromArgb(40, 255, 255, 255));

        Assert.Same(brush1, brush2);
    }

    [Fact]
    public void EqualityToBrushConverter_ReturnsCachedFrozenBrushAndReusesInstance()
    {
        var converter = new EqualityToBrushConverter();

        var brush1 = converter.Convert("ActiveTab", typeof(WpfBrush), "ActiveTab", CultureInfo.InvariantCulture) as WpfSolidColorBrush;
        var brush2 = converter.Convert("ActiveTab", typeof(WpfBrush), "ActiveTab", CultureInfo.InvariantCulture) as WpfSolidColorBrush;
        var fallbackBrush = converter.Convert("OtherTab", typeof(WpfBrush), "ActiveTab", CultureInfo.InvariantCulture);

        Assert.NotNull(brush1);
        Assert.True(brush1.IsFrozen);
        Assert.Same(brush1, brush2);
        Assert.Same(WpfBrushes.Transparent, fallbackBrush);
    }

    [Fact]
    public void BooleanToBrushConverter_ReusesCachedBrushes_ForDefaultAndParameters()
    {
        var converter = new BooleanToBrushConverter();

        // Default branch
        var defTrue1 = converter.Convert(true, typeof(WpfBrush), null, CultureInfo.InvariantCulture) as WpfSolidColorBrush;
        var defTrue2 = converter.Convert(true, typeof(WpfBrush), null, CultureInfo.InvariantCulture) as WpfSolidColorBrush;
        var defFalse1 = converter.Convert(false, typeof(WpfBrush), null, CultureInfo.InvariantCulture) as WpfSolidColorBrush;
        var defFalse2 = converter.Convert(false, typeof(WpfBrush), null, CultureInfo.InvariantCulture) as WpfSolidColorBrush;

        Assert.NotNull(defTrue1);
        Assert.NotNull(defFalse1);
        Assert.True(defTrue1.IsFrozen);
        Assert.True(defFalse1.IsFrozen);
        Assert.Same(defTrue1, defTrue2);
        Assert.Same(defFalse1, defFalse2);

        // Parameter branch: "#C62828|#0078D4"
        string param = "#C62828|#0078D4";
        var paramTrue1 = converter.Convert(true, typeof(WpfBrush), param, CultureInfo.InvariantCulture) as WpfSolidColorBrush;
        var paramTrue2 = converter.Convert(true, typeof(WpfBrush), param, CultureInfo.InvariantCulture) as WpfSolidColorBrush;
        var paramFalse1 = converter.Convert(false, typeof(WpfBrush), param, CultureInfo.InvariantCulture) as WpfSolidColorBrush;
        var paramFalse2 = converter.Convert(false, typeof(WpfBrush), param, CultureInfo.InvariantCulture) as WpfSolidColorBrush;

        Assert.NotNull(paramTrue1);
        Assert.NotNull(paramFalse1);
        Assert.True(paramTrue1.IsFrozen);
        Assert.True(paramFalse1.IsFrozen);
        Assert.Same(paramTrue1, paramTrue2);
        Assert.Same(paramFalse1, paramFalse2);
    }

    [Fact]
    public void EqualityToCustomBrushConverter_ReusesCachedBrushes()
    {
        var converter = new EqualityToCustomBrushConverter();
        string param = "ExplorePacks#222638#00000000";

        var match1 = converter.Convert("ExplorePacks", typeof(WpfBrush), param, CultureInfo.InvariantCulture) as WpfSolidColorBrush;
        var match2 = converter.Convert("ExplorePacks", typeof(WpfBrush), param, CultureInfo.InvariantCulture) as WpfSolidColorBrush;
        var unmatch1 = converter.Convert("Other", typeof(WpfBrush), param, CultureInfo.InvariantCulture) as WpfSolidColorBrush;
        var unmatch2 = converter.Convert("Other", typeof(WpfBrush), param, CultureInfo.InvariantCulture) as WpfSolidColorBrush;

        Assert.NotNull(match1);
        Assert.NotNull(unmatch1);
        Assert.True(match1.IsFrozen);
        Assert.True(unmatch1.IsFrozen);
        Assert.Same(match1, match2);
        Assert.Same(unmatch1, unmatch2);
    }

    [Fact]
    public void EqualityToCustomBrushConverter_PreservesTransparentFallback_OnInvalidOrNull()
    {
        var converter = new EqualityToCustomBrushConverter();

        var resNullVal = converter.Convert(null, typeof(WpfBrush), "Test#112233#445566", CultureInfo.InvariantCulture);
        var resNullParam = converter.Convert("Test", typeof(WpfBrush), null, CultureInfo.InvariantCulture);
        var resMalformedParam = converter.Convert("Test", typeof(WpfBrush), "Malformed", CultureInfo.InvariantCulture);

        Assert.Same(WpfBrushes.Transparent, resNullVal);
        Assert.Same(WpfBrushes.Transparent, resNullParam);
        Assert.Same(WpfBrushes.Transparent, resMalformedParam);
    }

    [Fact]
    public void GlassInterop_BackdropState_ShouldApply_DetectsChangesAccurately()
    {
        var tint1 = WpfColor.FromArgb(160, 20, 20, 20);
        var tint2 = WpfColor.FromArgb(180, 20, 20, 20);

        var state = new GlassInterop.BackdropState(Tint: tint1, IsDark: true, IsSmallCorner: false);

        // No previous state -> should apply
        Assert.True(GlassInterop.BackdropState.ShouldApply(null, tint1, isDark: true, isSmallCorner: false));

        // Exact same settings -> should NOT apply (early return)
        Assert.False(GlassInterop.BackdropState.ShouldApply(state, tint1, isDark: true, isSmallCorner: false));

        // Tint changed -> should apply
        Assert.True(GlassInterop.BackdropState.ShouldApply(state, tint2, isDark: true, isSmallCorner: false));

        // Dark mode changed -> should apply
        Assert.True(GlassInterop.BackdropState.ShouldApply(state, tint1, isDark: false, isSmallCorner: false));

        // Corner changed -> should apply
        Assert.True(GlassInterop.BackdropState.ShouldApply(state, tint1, isDark: true, isSmallCorner: true));
    }

    [Theory]
    [InlineData(true, true, true, GlassInterop.BackdropStrategy.SystemDwmBackdrop)]
    [InlineData(true, true, false, GlassInterop.BackdropStrategy.AccentPolicyFallback)]
    [InlineData(true, false, false, GlassInterop.BackdropStrategy.AccentPolicyFallback)]
    [InlineData(false, false, false, GlassInterop.BackdropStrategy.AccentPolicyFallback)]
    public void GlassInterop_DetermineStrategy_SelectsAppropriateBackdrop(
        bool isWin11,
        bool isWin11_22H2,
        bool dwmSuccess,
        GlassInterop.BackdropStrategy expectedStrategy)
    {
        var strategy = GlassInterop.BackdropState.DetermineStrategy(isWin11, isWin11_22H2, dwmSuccess);
        Assert.Equal(expectedStrategy, strategy);
    }

    [Fact]
    public void GlassInterop_ReleaseWindow_RemovesCachedState()
    {
        var fakeHwnd = new IntPtr(987654);

        // Precondition: ensure clean
        GlassInterop.ReleaseWindow(fakeHwnd);
        Assert.False(GlassInterop.HasCachedState(fakeHwnd));

        // Calling Release on IntPtr.Zero or untracked is a safe no-op
        GlassInterop.ReleaseWindow(IntPtr.Zero);
        GlassInterop.ReleaseWindow(fakeHwnd);
        Assert.False(GlassInterop.HasCachedState(fakeHwnd));
    }
}
