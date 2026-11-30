using System.IO;
using OmniWidget.Core.Storage;
using Xunit;

namespace OmniWidget.Tests;

public class WidgetStorageServiceTests : IDisposable
{
    private readonly string _tempFile;
    private readonly WidgetStorageService _storageService;

    public WidgetStorageServiceTests()
    {
        _tempFile = Path.Combine(Path.GetTempPath(), $"omniwidget_test_{Guid.NewGuid()}.json");
        _storageService = new WidgetStorageService(_tempFile);
    }

    [Fact]
    public void SaveLayout_And_GetLayout_PersistsCoordinatesAndMonitor()
    {
        var config = new WidgetLayoutConfig(
            WidgetId: "omniwidget.base.clock",
            LeftDip: 120.5,
            TopDip: 85.0,
            WidthDip: 172.0,
            HeightDip: 80.0,
            MonitorDeviceName: @"\\.\DISPLAY1",
            IsGhostMode: true,
            IsVisible: true
        );

        _storageService.SaveLayout(config);

        var retrieved = _storageService.GetLayout("omniwidget.base.clock");
        Assert.NotNull(retrieved);
        Assert.Equal(120.5, retrieved.LeftDip);
        Assert.Equal(85.0, retrieved.TopDip);
        Assert.Equal(172.0, retrieved.WidthDip);
        Assert.Equal(80.0, retrieved.HeightDip);
        Assert.Equal(@"\\.\DISPLAY1", retrieved.MonitorDeviceName);
        Assert.True(retrieved.IsGhostMode);
        Assert.True(retrieved.IsVisible);
    }

    [Fact]
    public void GetAllLayouts_ReturnsAllSavedWidgets()
    {
        var clock = new WidgetLayoutConfig("clock", 10, 20, 172, 80, "DISPLAY1", false, true);
        var lunar = new WidgetLayoutConfig("lunar", 10, 120, 172, 172, "DISPLAY1", true, true);

        _storageService.SaveLayout(clock);
        _storageService.SaveLayout(lunar);

        var all = _storageService.GetAllLayouts();
        Assert.Equal(2, all.Count);
        Assert.True(all.ContainsKey("clock"));
        Assert.True(all.ContainsKey("lunar"));
    }

    [Fact]
    public void Load_WhenPrimaryIsCorrupt_RestoresAndPreservesBackup()
    {
        var first = new WidgetLayoutConfig("clock", 10, 20, 172, 80, "DISPLAY1", false, true);
        _storageService.SaveLayout(first);
        _storageService.SaveLayout(first with { LeftDip = 50 });
        File.WriteAllText(_tempFile, "{");

        var recovered = new WidgetStorageService(_tempFile);
        Assert.Equal(first, recovered.GetLayout("clock"));
        recovered.SaveLayout(first with { LeftDip = 90 });
        Assert.Equal(90, new WidgetStorageService(_tempFile).GetLayout("clock")!.LeftDip);

        File.WriteAllText(_tempFile, "{");
        Assert.Equal(first, new WidgetStorageService(_tempFile).GetLayout("clock"));
    }

    [Fact]
    public void Load_WithStandaloneLayout_KeepsAuraDeskPositionsAndImportsMissingLayouts()
    {
        string legacyPath = _tempFile + ".legacy";
        var clock = new WidgetLayoutConfig("clock", 10, 20, 172, 80, "DISPLAY1", false, true);
        var notes = clock with { WidgetId = "notes", TopDip = 150 };
        var legacy = new WidgetStorageService(legacyPath);
        legacy.SaveLayout(clock);
        legacy.SaveLayout(notes);
        var integratedClock = clock with { LeftDip = 200 };
        _storageService.SaveLayout(integratedClock);

        try
        {
            var merged = new WidgetStorageService(_tempFile, legacyPath);
            Assert.Equal(integratedClock, merged.GetLayout("clock"));
            Assert.Equal(notes, merged.GetLayout("notes"));
            merged.SaveLayout(notes with { TopDip = 250 });
            Assert.Equal(250, new WidgetStorageService(_tempFile).GetLayout("notes")!.TopDip);
            Assert.Equal(notes, new WidgetStorageService(legacyPath).GetLayout("notes"));
        }
        finally
        {
            File.Delete(legacyPath);
            File.Delete(legacyPath + ".bak");
        }
    }

    public void Dispose()
    {
        try
        {
            File.Delete(_tempFile + ".bak");
            if (File.Exists(_tempFile))
            {
                File.Delete(_tempFile);
            }
        }
        catch { }
    }
}
