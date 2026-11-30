using System;
using System.IO;
using Xunit;

namespace OmniWidget.Tests;

/// <summary>
/// Regression tests verifying that DynamicIslandWindow does not render a gray rectangular backdrop
/// by ensuring it does not invoke GlassInterop.EnableAcrylic or SetHardwareRoundedCorners on the host HWND,
/// and preserves transparent borderless window styling.
/// </summary>
public class DynamicIslandWindowBackdropRegressionTests
{
    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            if (File.Exists(Path.Combine(dir, "OmniWidget.sln")))
            {
                return dir;
            }

            var parent = Directory.GetParent(dir);
            if (parent == null) break;
            dir = parent.FullName;
        }

        throw new DirectoryNotFoundException("Could not find OmniWidget.sln starting from " + AppContext.BaseDirectory);
    }

    [Fact]
    public void DynamicIslandWindow_SourceCode_DoesNotInvokeEnableAcrylicOrSetHardwareRoundedCorners()
    {
        var repoRoot = FindRepoRoot();
        var csPath = Path.Combine(repoRoot, "src", "OmniWidget.App", "Island", "Views", "DynamicIslandWindow.xaml.cs");
        Assert.True(File.Exists(csPath), $"File must exist: {csPath}");

        var code = File.ReadAllText(csPath);

        // Host HWND must not have Acrylic, Mica, or GlassInterop enabled
        Assert.DoesNotContain("EnableAcrylic", code);
        Assert.DoesNotContain("EnableMica", code);
        Assert.DoesNotContain("GlassInterop", code);

        // Host HWND must not call SetHardwareRoundedCorners (avoids DWMWCP_ROUND + DwmExtendFrameIntoClientArea producing frame/shadow)
        Assert.DoesNotContain("SetHardwareRoundedCorners", code);

        // Host HWND should not declare acrylic tint colors
        Assert.DoesNotContain("OledAcrylicTint", code);
    }

    [Fact]
    public void DynamicIslandWindow_Xaml_PreservesTransparentBorderlessHostAttributes()
    {
        var repoRoot = FindRepoRoot();
        var xamlPath = Path.Combine(repoRoot, "src", "OmniWidget.App", "Island", "Views", "DynamicIslandWindow.xaml");
        Assert.True(File.Exists(xamlPath), $"File must exist: {xamlPath}");

        var xaml = File.ReadAllText(xamlPath);

        // Host window must be transparent and borderless
        Assert.Contains("WindowStyle=\"None\"", xaml);
        Assert.Contains("AllowsTransparency=\"True\"", xaml);
        Assert.Contains("Background=\"Transparent\"", xaml);
        Assert.Contains("Width=\"432\"", xaml);
        Assert.Contains("Height=\"160\"", xaml);

        // Inactive host background must not apply blur/shadow effects
        Assert.DoesNotContain("DropShadowEffect", xaml);
        Assert.DoesNotContain("BlurEffect", xaml);
    }
}
