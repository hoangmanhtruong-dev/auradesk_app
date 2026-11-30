using System.Diagnostics;
using System.Text.Json;
using OmniWidget.Core.Models;

namespace OmniWidget.Core.Storage;

public record WidgetLayoutConfig(
    string WidgetId,
    double LeftDip,
    double TopDip,
    double WidthDip,
    double HeightDip,
    string MonitorDeviceName,
    bool IsGhostMode,
    bool IsVisible
);

public interface IWidgetStorageService
{
    WidgetLayoutConfig? GetLayout(string widgetId);
    void SaveLayout(WidgetLayoutConfig config);
    IReadOnlyDictionary<string, WidgetLayoutConfig> GetAllLayouts();
}

public class WidgetStorageService : IWidgetStorageService
{
    private readonly string _configFilePath;
    private readonly Dictionary<string, WidgetLayoutConfig> _layouts = new();
    private readonly object _lock = new();
    private bool _primaryIsValid;

    public WidgetStorageService(string? customPath = null, string? legacyPath = null)
    {
        _configFilePath = customPath ?? StandaloneLayoutPath;
        if (customPath == null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_configFilePath)!);
        }
        Load(legacyPath);
    }

    public static string StandaloneLayoutPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "OmniWidget", "widgets_layout.json");

    private void Load(string? legacyPath)
    {
        lock (_lock)
        {
            _primaryIsValid = TryLoad(_configFilePath);
            if (!_primaryIsValid)
            {
                TryLoad(_configFilePath + ".bak");
            }

            if (legacyPath != null && !TryLoad(legacyPath, keepExisting: true))
            {
                TryLoad(legacyPath + ".bak", keepExisting: true);
            }
        }
    }

    private bool TryLoad(string path, bool keepExisting = false)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            var layouts = JsonSerializer.Deserialize<List<WidgetLayoutConfig>>(File.ReadAllText(path));
            if (layouts == null || layouts.Any(layout => string.IsNullOrWhiteSpace(layout?.WidgetId)))
            {
                throw new JsonException("Invalid widget layout.");
            }

            foreach (var layout in layouts)
            {
                if (keepExisting)
                    _layouts.TryAdd(layout.WidgetId, layout);
                else
                    _layouts[layout.WidgetId] = layout;
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Trace.TraceWarning("Could not read widget layout {0}: {1}", path, ex.Message);
            return false;
        }
    }

    public WidgetLayoutConfig? GetLayout(string widgetId)
    {
        lock (_lock)
        {
            return _layouts.TryGetValue(widgetId, out var config) ? config : null;
        }
    }

    public void SaveLayout(WidgetLayoutConfig config)
    {
        lock (_lock)
        {
            _layouts[config.WidgetId] = config;
            string temporaryPath = _configFilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                string json = JsonSerializer.Serialize(_layouts.Values.ToList(), new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(temporaryPath, json);
                if (_primaryIsValid && File.Exists(_configFilePath))
                {
                    File.Replace(temporaryPath, _configFilePath, _configFilePath + ".bak");
                }
                else
                {
                    File.Move(temporaryPath, _configFilePath, overwrite: true);
                }

                _primaryIsValid = true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Trace.TraceWarning("Could not save widget layout {0}: {1}", _configFilePath, ex.Message);
            }
            finally
            {
                try
                {
                    File.Delete(temporaryPath);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Trace.TraceWarning("Could not remove temporary layout {0}: {1}", temporaryPath, ex.Message);
                }
            }
        }
    }

    public IReadOnlyDictionary<string, WidgetLayoutConfig> GetAllLayouts()
    {
        lock (_lock)
        {
            return new Dictionary<string, WidgetLayoutConfig>(_layouts);
        }
    }
}
