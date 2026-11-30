using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;

namespace OmniWidget.App.Services;

/// <summary>
/// Thread-safe implementation of <see cref="IWidgetPerformanceProfiler"/> providing on-demand snapshot capture,
/// bounded in-memory diagnostic history, and bounded JSONL file persistence with single-file rollover.
/// </summary>
/// <remarks>
/// IMPORTANT: Process-level memory and handle deltas reported by this profiler are diagnostic estimates across
/// the shared application process, not exact per-widget ownership. All widgets and UI components share
/// the same underlying process resources.
/// 
/// Profiling operations are non-blocking, do not trigger forced garbage collection or background polling,
/// and swallow internal failures safely to guarantee zero impact on host stability.
/// </remarks>
public sealed class WidgetPerformanceProfiler : IWidgetPerformanceProfiler
{
    private readonly object _recentLock = new();
    private readonly object _fileLock = new();

    private readonly List<WidgetPerformanceRecord> _recentRecords = new();
    private readonly Func<WidgetPerformanceSnapshot>? _snapshotProvider;

    private readonly string _logFilePath;
    private readonly string _rolloverFilePath;
    private readonly long _maxFileSizeBytes;
    private readonly int _maxRecentRecords;

    /// <summary>
    /// Gets the resolved path to the primary JSONL log file.
    /// </summary>
    public string LogFilePath => _logFilePath;

    /// <summary>
    /// Gets the resolved path to the rollover JSONL log file.
    /// </summary>
    public string RolloverFilePath => _rolloverFilePath;

    /// <summary>
    /// Gets the maximum file size in bytes before rollover is triggered.
    /// </summary>
    public long MaxFileSizeBytes => _maxFileSizeBytes;

    /// <summary>
    /// Gets the maximum number of recent records retained in memory.
    /// </summary>
    public int MaxRecentRecords => _maxRecentRecords;

    /// <summary>
    /// Initializes a new instance with default configuration.
    /// </summary>
    public WidgetPerformanceProfiler()
        : this(new WidgetPerformanceProfilerOptions())
    {
    }

    /// <summary>
    /// Initializes a new instance with custom options and an optional custom snapshot provider for testing.
    /// </summary>
    public WidgetPerformanceProfiler(
        WidgetPerformanceProfilerOptions options,
        Func<WidgetPerformanceSnapshot>? snapshotProvider = null)
    {
        var opt = options ?? new WidgetPerformanceProfilerOptions();
        _logFilePath = opt.LogFilePath ?? string.Empty;
        _rolloverFilePath = opt.RolloverFilePath ?? (!string.IsNullOrWhiteSpace(_logFilePath) ? $"{_logFilePath}.1" : string.Empty);
        _maxFileSizeBytes = opt.MaxFileSizeBytes;
        _maxRecentRecords = opt.MaxRecentRecords;
        _snapshotProvider = snapshotProvider;
    }

    /// <summary>
    /// Initializes a new instance with explicit path and size parameters for deterministic testing.
    /// </summary>
    public WidgetPerformanceProfiler(
        string logFilePath,
        long maxFileSizeBytes = WidgetPerformanceProfilerOptions.DefaultMaxFileSizeBytes,
        int maxRecentRecords = WidgetPerformanceProfilerOptions.DefaultMaxRecentRecords,
        Func<WidgetPerformanceSnapshot>? snapshotProvider = null)
        : this(new WidgetPerformanceProfilerOptions
        {
            LogFilePath = logFilePath,
            MaxFileSizeBytes = maxFileSizeBytes,
            MaxRecentRecords = maxRecentRecords
        }, snapshotProvider)
    {
    }

    /// <inheritdoc />
    public WidgetPerformanceSnapshot CaptureSnapshot()
    {
        try
        {
            if (_snapshotProvider != null)
            {
                return _snapshotProvider();
            }

            // GetTotalMemory with forceFullCollection: false avoids forcing a garbage collection
            long managedHeap = GC.GetTotalMemory(forceFullCollection: false);

            using var process = Process.GetCurrentProcess();
            process.Refresh();

            return new WidgetPerformanceSnapshot(
                ManagedHeapBytes: managedHeap,
                PrivateMemoryBytes: process.PrivateMemorySize64,
                WorkingSetBytes: process.WorkingSet64,
                HandleCount: process.HandleCount,
                CapturedAtUtc: DateTimeOffset.UtcNow);
        }
        catch
        {
            // Swallowed safely: profiling failures must never crash the host application
            return WidgetPerformanceSnapshot.Empty;
        }
    }

    /// <inheritdoc />
    public WidgetPerformanceRecord? Record(
        string widgetId,
        string operation,
        TimeSpan elapsed,
        WidgetPerformanceSnapshot before,
        WidgetPerformanceSnapshot after)
    {
        return Record(widgetId, operation, elapsed.TotalMilliseconds, before, after);
    }

    /// <inheritdoc />
    public WidgetPerformanceRecord? Record(
        string widgetId,
        string operation,
        double elapsedMilliseconds,
        WidgetPerformanceSnapshot before,
        WidgetPerformanceSnapshot after)
    {
        try
        {
            var record = new WidgetPerformanceRecord
            {
                TimestampUtc = DateTimeOffset.UtcNow,
                WidgetId = widgetId ?? string.Empty,
                Operation = operation ?? string.Empty,
                ElapsedMilliseconds = elapsedMilliseconds,
                ManagedHeapBytes = after.ManagedHeapBytes,
                PrivateMemoryBytes = after.PrivateMemoryBytes,
                WorkingSetBytes = after.WorkingSetBytes,
                HandleCount = after.HandleCount,
                ManagedHeapDeltaBytes = after.ManagedHeapBytes - before.ManagedHeapBytes,
                PrivateMemoryDeltaBytes = after.PrivateMemoryBytes - before.PrivateMemoryBytes,
                WorkingSetDeltaBytes = after.WorkingSetBytes - before.WorkingSetBytes,
                HandleCountDelta = after.HandleCount - before.HandleCount
            };

            if (_maxRecentRecords > 0)
            {
                lock (_recentLock)
                {
                    _recentRecords.Add(record);
                    while (_recentRecords.Count > _maxRecentRecords)
                    {
                        _recentRecords.RemoveAt(0);
                    }
                }
            }

            PersistRecord(record);

            return record;
        }
        catch
        {
            // Swallowed safely: profiling failures must never crash the host application
            return null;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<WidgetPerformanceRecord> RecentRecords
    {
        get
        {
            try
            {
                lock (_recentLock)
                {
                    return _recentRecords.ToArray();
                }
            }
            catch
            {
                return Array.Empty<WidgetPerformanceRecord>();
            }
        }
    }

    private void PersistRecord(WidgetPerformanceRecord record)
    {
        if (string.IsNullOrWhiteSpace(_logFilePath) || _maxFileSizeBytes <= 0)
        {
            return;
        }

        try
        {
            lock (_fileLock)
            {
                var directory = Path.GetDirectoryName(_logFilePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                if (File.Exists(_logFilePath))
                {
                    var fileInfo = new FileInfo(_logFilePath);
                    if (fileInfo.Length >= _maxFileSizeBytes)
                    {
                        PerformRollover();
                    }
                }

                var line = JsonSerializer.Serialize(record);
                File.AppendAllText(_logFilePath, line + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch
        {
            // Swallowed safely: I/O errors (permissions, disk full) must not propagate
        }
    }

    private void PerformRollover()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_rolloverFilePath))
            {
                return;
            }

            if (File.Exists(_rolloverFilePath))
            {
                File.Delete(_rolloverFilePath);
            }

            File.Move(_logFilePath, _rolloverFilePath);
        }
        catch
        {
            // Swallowed safely: rollover failure must not throw-through
        }
    }
}
