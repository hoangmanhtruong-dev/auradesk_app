using System.IO;

namespace OmniWidget.App.Services;

/// <summary>
/// Configuration options for <see cref="WidgetPerformanceProfiler"/>.
/// </summary>
public sealed class WidgetPerformanceProfilerOptions
{
    /// <summary>
    /// Default maximum file size before rollover (512 KB).
    /// </summary>
    public const long DefaultMaxFileSizeBytes = 512 * 1024;

    /// <summary>
    /// Default maximum number of recent records retained in memory.
    /// </summary>
    public const int DefaultMaxRecentRecords = 100;

    /// <summary>
    /// Path to the primary JSONL log file.
    /// Defaults to %LocalAppData%/OmniWidget/Diagnostics/widget_performance.jsonl.
    /// </summary>
    public string LogFilePath { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "OmniWidget", "Diagnostics", "widget_performance.jsonl");

    /// <summary>
    /// Optional explicit path to the single rollover file.
    /// If null, defaults to {LogFilePath}.1.
    /// </summary>
    public string? RolloverFilePath { get; set; }

    /// <summary>
    /// Maximum size of the primary log file in bytes before rollover occurs. Default is 512 KB.
    /// </summary>
    public long MaxFileSizeBytes { get; set; } = DefaultMaxFileSizeBytes;

    /// <summary>
    /// Maximum number of in-memory recent records kept. Default is 100.
    /// </summary>
    public int MaxRecentRecords { get; set; } = DefaultMaxRecentRecords;
}
