namespace OmniWidget.App.Services;

/// <summary>
/// A point-in-time snapshot of managed heap and process-level metrics for performance profiling.
/// </summary>
public readonly record struct WidgetPerformanceSnapshot(
    long ManagedHeapBytes,
    long PrivateMemoryBytes,
    long WorkingSetBytes,
    int HandleCount,
    DateTimeOffset CapturedAtUtc = default)
{
    /// <summary>
    /// Gets an empty snapshot with zeroed metrics.
    /// </summary>
    public static WidgetPerformanceSnapshot Empty => new(0, 0, 0, 0, DateTimeOffset.UtcNow);
}
