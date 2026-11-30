namespace OmniWidget.App.Services;

/// <summary>
/// A diagnostic profiling record capturing execution duration and process-level resource metrics.
/// </summary>
/// <remarks>
/// IMPORTANT: Process-level memory and handle deltas are diagnostic estimates across the entire shared process,
/// not exact per-widget ownership, as multiple widgets, background workers, and framework subsystems share the same runtime.
/// </remarks>
public sealed record WidgetPerformanceRecord
{
    /// <summary>
    /// UTC timestamp when the operation was recorded.
    /// </summary>
    public DateTimeOffset TimestampUtc { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Identifier of the widget that was profiled.
    /// </summary>
    public string WidgetId { get; init; } = string.Empty;

    /// <summary>
    /// Name or type of the operation profiled (e.g., "Render", "Update", "StateChanged").
    /// </summary>
    public string Operation { get; init; } = string.Empty;

    /// <summary>
    /// Elapsed duration of the operation in milliseconds.
    /// </summary>
    public double ElapsedMilliseconds { get; init; }

    /// <summary>
    /// Managed heap allocation in bytes at the time the record was captured.
    /// </summary>
    public long ManagedHeapBytes { get; init; }

    /// <summary>
    /// Total process private bytes allocated by the operating system at the time of recording.
    /// </summary>
    public long PrivateMemoryBytes { get; init; }

    /// <summary>
    /// Total process physical memory (working set) in bytes at the time of recording.
    /// </summary>
    public long WorkingSetBytes { get; init; }

    /// <summary>
    /// Total process operating system handle count at the time of recording.
    /// </summary>
    public int HandleCount { get; init; }

    /// <summary>
    /// Change in managed heap bytes between snapshot capture points.
    /// Note: Process-level memory and handle deltas are diagnostic estimates across the shared process,
    /// not exact per-widget ownership, as multiple widgets and runtime services coexist in the same process.
    /// </summary>
    public long ManagedHeapDeltaBytes { get; init; }

    /// <summary>
    /// Change in process private memory bytes between snapshot capture points.
    /// Diagnostic estimate across the process, not exact per-widget ownership.
    /// </summary>
    public long PrivateMemoryDeltaBytes { get; init; }

    /// <summary>
    /// Change in process working set bytes between snapshot capture points.
    /// Diagnostic estimate across the process, not exact per-widget ownership.
    /// </summary>
    public long WorkingSetDeltaBytes { get; init; }

    /// <summary>
    /// Change in process OS handle count between snapshot capture points.
    /// Diagnostic estimate across the process, not exact per-widget ownership.
    /// </summary>
    public int HandleCountDelta { get; init; }
}
