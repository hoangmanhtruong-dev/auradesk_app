namespace OmniWidget.App.Services;

/// <summary>
/// Provides lightweight, on-demand performance profiling for desktop widgets.
/// </summary>
/// <remarks>
/// IMPORTANT: Process-level memory and handle deltas captured by this profiler are diagnostic estimates across
/// the shared process and not exact per-widget ownership, as all widgets run in the same host process.
/// All operations are non-blocking and safe from throw-through exceptions.
/// </remarks>
public interface IWidgetPerformanceProfiler
{
    /// <summary>
    /// Captures a point-in-time snapshot of process and managed heap metrics without forcing garbage collection.
    /// </summary>
    /// <returns>A snapshot containing current heap and process memory/handle metrics.</returns>
    WidgetPerformanceSnapshot CaptureSnapshot();

    /// <summary>
    /// Records an operation measurement with an elapsed TimeSpan duration and before/after snapshots.
    /// </summary>
    /// <param name="widgetId">Identifier of the widget being profiled.</param>
    /// <param name="operation">The operation name (e.g., "Render", "Update").</param>
    /// <param name="elapsed">The elapsed duration of the operation.</param>
    /// <param name="before">Snapshot taken before the operation began.</param>
    /// <param name="after">Snapshot taken after the operation completed.</param>
    /// <returns>The created record, or null if an isolated failure occurred.</returns>
    WidgetPerformanceRecord? Record(
        string widgetId,
        string operation,
        TimeSpan elapsed,
        WidgetPerformanceSnapshot before,
        WidgetPerformanceSnapshot after);

    /// <summary>
    /// Records an operation measurement with elapsed milliseconds and before/after snapshots.
    /// </summary>
    /// <param name="widgetId">Identifier of the widget being profiled.</param>
    /// <param name="operation">The operation name (e.g., "Render", "Update").</param>
    /// <param name="elapsedMilliseconds">The elapsed duration in milliseconds.</param>
    /// <param name="before">Snapshot taken before the operation began.</param>
    /// <param name="after">Snapshot taken after the operation completed.</param>
    /// <returns>The created record, or null if an isolated failure occurred.</returns>
    WidgetPerformanceRecord? Record(
        string widgetId,
        string operation,
        double elapsedMilliseconds,
        WidgetPerformanceSnapshot before,
        WidgetPerformanceSnapshot after);

    /// <summary>
    /// Gets a bounded, read-only collection of recent profiling records in chronological order.
    /// </summary>
    IReadOnlyList<WidgetPerformanceRecord> RecentRecords { get; }
}
