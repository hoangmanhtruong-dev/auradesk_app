using System.IO;
using System.Text.Json;
using OmniWidget.App.Services;

namespace OmniWidget.Tests;

public class WidgetPerformanceProfilerTests : IDisposable
{
    private readonly string _testDirectory;

    public WidgetPerformanceProfilerTests()
    {
        _testDirectory = Path.Combine(Path.GetTempPath(), "OmniWidget_ProfilerTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testDirectory);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_testDirectory))
            {
                Directory.Delete(_testDirectory, recursive: true);
            }
        }
        catch
        {
            // Best effort cleanup
        }
    }

    [Fact]
    public void Record_ComputesExpectedFieldsAndDeltas()
    {
        // Arrange
        var logFile = Path.Combine(_testDirectory, "test_fields.jsonl");
        var profiler = new WidgetPerformanceProfiler(logFile, maxFileSizeBytes: 1024 * 1024, maxRecentRecords: 10);

        var before = new WidgetPerformanceSnapshot(
            ManagedHeapBytes: 10_000_000,
            PrivateMemoryBytes: 50_000_000,
            WorkingSetBytes: 60_000_000,
            HandleCount: 500,
            CapturedAtUtc: DateTimeOffset.UtcNow.AddSeconds(-1));

        var after = new WidgetPerformanceSnapshot(
            ManagedHeapBytes: 12_500_000,
            PrivateMemoryBytes: 51_200_000,
            WorkingSetBytes: 62_000_000,
            HandleCount: 508,
            CapturedAtUtc: DateTimeOffset.UtcNow);

        var elapsed = TimeSpan.FromMilliseconds(75.5);

        // Act
        var record = profiler.Record("omniwidget.base.clock", "Render", elapsed, before, after);

        // Assert
        Assert.NotNull(record);
        Assert.Equal("omniwidget.base.clock", record.WidgetId);
        Assert.Equal("Render", record.Operation);
        Assert.Equal(75.5, record.ElapsedMilliseconds);

        // Resource values (at point after operation)
        Assert.Equal(12_500_000, record.ManagedHeapBytes);
        Assert.Equal(51_200_000, record.PrivateMemoryBytes);
        Assert.Equal(62_000_000, record.WorkingSetBytes);
        Assert.Equal(508, record.HandleCount);

        // Diagnostic estimate deltas: after - before
        Assert.Equal(2_500_000, record.ManagedHeapDeltaBytes);
        Assert.Equal(1_200_000, record.PrivateMemoryDeltaBytes);
        Assert.Equal(2_000_000, record.WorkingSetDeltaBytes);
        Assert.Equal(8, record.HandleCountDelta);

        // Timestamp is recent UTC
        Assert.True((DateTimeOffset.UtcNow - record.TimestampUtc).TotalSeconds < 5);

        // Record exists in bounded recent history
        Assert.Single(profiler.RecentRecords);
        Assert.Same(record, profiler.RecentRecords[0]);
    }

    [Fact]
    public void Record_SupportsSignedDeltas_WhenResourcesDecrease()
    {
        // Arrange: Verify signed deltas (e.g., memory reclaimed or handles closed)
        var logFile = Path.Combine(_testDirectory, "test_negative_deltas.jsonl");
        var profiler = new WidgetPerformanceProfiler(logFile, maxFileSizeBytes: 1024 * 1024, maxRecentRecords: 10);

        var before = new WidgetPerformanceSnapshot(
            ManagedHeapBytes: 20_000_000,
            PrivateMemoryBytes: 80_000_000,
            WorkingSetBytes: 90_000_000,
            HandleCount: 600);

        var after = new WidgetPerformanceSnapshot(
            ManagedHeapBytes: 15_000_000,
            PrivateMemoryBytes: 78_000_000,
            WorkingSetBytes: 85_000_000,
            HandleCount: 590);

        // Act
        var record = profiler.Record("omniwidget.studylocal.schedule", "Cleanup", 12.0, before, after);

        // Assert: Process deltas correctly reflect diagnostic decreases
        Assert.NotNull(record);
        Assert.Equal(-5_000_000, record.ManagedHeapDeltaBytes);
        Assert.Equal(-2_000_000, record.PrivateMemoryDeltaBytes);
        Assert.Equal(-5_000_000, record.WorkingSetDeltaBytes);
        Assert.Equal(-10, record.HandleCountDelta);
    }

    [Fact]
    public void RecentRecords_BoundedToConfiguredCapacity()
    {
        // Arrange: Capacity bounded to 3 records
        var logFile = Path.Combine(_testDirectory, "test_bounding.jsonl");
        var profiler = new WidgetPerformanceProfiler(logFile, maxFileSizeBytes: 1024 * 1024, maxRecentRecords: 3);

        var snap = new WidgetPerformanceSnapshot(1000, 2000, 3000, 100);

        // Act: Insert 5 records
        profiler.Record("w1", "op1", 1.0, snap, snap);
        profiler.Record("w1", "op2", 2.0, snap, snap);
        profiler.Record("w1", "op3", 3.0, snap, snap);
        profiler.Record("w1", "op4", 4.0, snap, snap);
        profiler.Record("w1", "op5", 5.0, snap, snap);

        // Assert: Only the 3 most recent records are retained (FIFO)
        var recent = profiler.RecentRecords;
        Assert.Equal(3, recent.Count);
        Assert.Equal("op3", recent[0].Operation);
        Assert.Equal("op4", recent[1].Operation);
        Assert.Equal("op5", recent[2].Operation);
    }

    [Fact]
    public void RecentRecords_WithZeroCapacity_RemainsEmptyWithoutThrowing()
    {
        // Arrange
        var logFile = Path.Combine(_testDirectory, "test_zero_capacity.jsonl");
        var profiler = new WidgetPerformanceProfiler(logFile, maxFileSizeBytes: 1024 * 1024, maxRecentRecords: 0);
        var snap = new WidgetPerformanceSnapshot(1000, 2000, 3000, 100);

        // Act
        var record = profiler.Record("w1", "op1", 10.0, snap, snap);

        // Assert
        Assert.NotNull(record);
        Assert.Empty(profiler.RecentRecords);
    }

    [Fact]
    public void PersistJsonl_RollsOverWhenExceedingMaxSize()
    {
        // Arrange: small max size (250 bytes) so each record line (~200+ bytes) triggers rollover
        var logFile = Path.Combine(_testDirectory, "widget_performance.jsonl");
        var rolloverFile = logFile + ".1";
        var profiler = new WidgetPerformanceProfiler(logFile, maxFileSizeBytes: 250, maxRecentRecords: 10);

        var snap1 = new WidgetPerformanceSnapshot(1000, 2000, 3000, 10);
        var snap2 = new WidgetPerformanceSnapshot(1500, 2500, 3500, 15);

        // Act - Record 1: writes to primary file, under 250 bytes threshold
        var rec1 = profiler.Record("widget.one", "op1", 5.0, snap1, snap2);
        Assert.NotNull(rec1);
        Assert.True(File.Exists(logFile), "Primary log file must exist after first record.");
        Assert.False(File.Exists(rolloverFile), "Rollover file should not exist yet before threshold is hit.");

        // Record 2: First record made file reach ~200+ bytes. Adding second record pushes it beyond threshold or triggers next
        var rec2 = profiler.Record("widget.two", "op2", 8.0, snap1, snap2);
        Assert.NotNull(rec2);

        // Record 3: File now definitely >= 250 bytes; writing record 3 must trigger rollover
        var rec3 = profiler.Record("widget.three", "op3", 11.0, snap1, snap2);
        Assert.NotNull(rec3);

        // Assert
        Assert.True(File.Exists(logFile), "Primary file must exist.");
        Assert.True(File.Exists(rolloverFile), "Rollover file must exist after rollover.");

        // Read and validate JSONL structure from primary file
        var primaryLines = File.ReadAllLines(logFile);
        Assert.NotEmpty(primaryLines);
        foreach (var line in primaryLines)
        {
            var deserialized = JsonSerializer.Deserialize<WidgetPerformanceRecord>(line);
            Assert.NotNull(deserialized);
            Assert.False(string.IsNullOrEmpty(deserialized.WidgetId));
        }

        // Read and validate JSONL structure from rollover file
        var rolloverLines = File.ReadAllLines(rolloverFile);
        Assert.NotEmpty(rolloverLines);
        foreach (var line in rolloverLines)
        {
            var deserialized = JsonSerializer.Deserialize<WidgetPerformanceRecord>(line);
            Assert.NotNull(deserialized);
            Assert.False(string.IsNullOrEmpty(deserialized.WidgetId));
        }

        // Verify bounded growth: multiple subsequent records continue to only use the single rollover file
        for (int i = 4; i <= 10; i++)
        {
            profiler.Record($"widget.{i}", $"op{i}", 1.0 * i, snap1, snap2);
        }

        // Ensure no uncontrolled file proliferation (.2, .3, etc.)
        var allDiagnosticsFiles = Directory.GetFiles(_testDirectory, "widget_performance.jsonl*");
        Assert.Equal(2, allDiagnosticsFiles.Length); // Only widget_performance.jsonl and widget_performance.jsonl.1
    }

    [Fact]
    public void CaptureSnapshot_SwallowsExceptions_ReturnsEmpty()
    {
        // Arrange: Custom snapshot provider simulating a platform/OS access exception
        var options = new WidgetPerformanceProfilerOptions
        {
            LogFilePath = Path.Combine(_testDirectory, "test_failure_snap.jsonl")
        };

        var profiler = new WidgetPerformanceProfiler(
            options,
            snapshotProvider: () => throw new InvalidOperationException("Simulated platform query failure"));

        // Act: Should NOT throw
        var snapshot = profiler.CaptureSnapshot();

        // Assert: Safe fallback to empty snapshot
        Assert.Equal(0, snapshot.ManagedHeapBytes);
        Assert.Equal(0, snapshot.PrivateMemoryBytes);
        Assert.Equal(0, snapshot.WorkingSetBytes);
        Assert.Equal(0, snapshot.HandleCount);
    }

    [Fact]
    public void Record_SwallowsFilePersistenceErrors_DoesNotThrow()
    {
        // Arrange: Provide an invalid path that cannot be written to
        var invalidLogPath = @"Z:\ImpossibleDirectory_OmniWidget_12345\widget_performance.jsonl";
        var profiler = new WidgetPerformanceProfiler(invalidLogPath, maxFileSizeBytes: 1024, maxRecentRecords: 5);

        var snap = new WidgetPerformanceSnapshot(1000, 2000, 3000, 50);

        // Act & Assert: Must swallow the IO failure safely and still keep in-memory record
        var record = profiler.Record("omniwidget.base.clock", "Tick", 2.5, snap, snap);

        Assert.NotNull(record);
        Assert.Equal("omniwidget.base.clock", record.WidgetId);
        Assert.Single(profiler.RecentRecords);
    }

    [Fact]
    public void Record_HandlesNullArgumentsSafely()
    {
        // Arrange
        var logFile = Path.Combine(_testDirectory, "test_nulls.jsonl");
        var profiler = new WidgetPerformanceProfiler(logFile, maxFileSizeBytes: 1024 * 1024, maxRecentRecords: 5);

        // Act: Pass nulls for strings and default snapshots
        var record = profiler.Record(null!, null!, -1.0, default, default);

        // Assert: Must not throw, empty strings assigned
        Assert.NotNull(record);
        Assert.Equal(string.Empty, record.WidgetId);
        Assert.Equal(string.Empty, record.Operation);
        Assert.Equal(-1.0, record.ElapsedMilliseconds);
        Assert.Equal(0, record.ManagedHeapBytes);
        Assert.Equal(0, record.ManagedHeapDeltaBytes);
    }

    [Fact]
    public void CaptureSnapshot_DefaultImplementation_CapturesCurrentProcessMetrics()
    {
        // Arrange: Default implementation querying real process
        var profiler = new WidgetPerformanceProfiler();

        // Act
        var snapshot = profiler.CaptureSnapshot();

        // Assert: Process metrics are positive and realistic on Windows
        Assert.True(snapshot.ManagedHeapBytes > 0, "Managed heap bytes should be greater than zero.");
        Assert.True(snapshot.PrivateMemoryBytes > 0, "Private memory bytes should be greater than zero.");
        Assert.True(snapshot.WorkingSetBytes > 0, "Working set bytes should be greater than zero.");
        Assert.True(snapshot.HandleCount > 0, "Handle count should be greater than zero.");
    }
}
