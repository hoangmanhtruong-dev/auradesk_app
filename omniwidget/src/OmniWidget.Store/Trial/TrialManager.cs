// Public build: in-memory widget preview sessions. A preview lets a user try
// a locked widget for a short time; nothing is persisted.

namespace OmniWidget.Store.Trial;

public record TrialSession(
    string WidgetId,
    string PackId,
    DateTime StartedAtUtc,
    TimeSpan Duration,
    bool IsExpired)
{
    public TimeSpan RemainingTime
    {
        get
        {
            var remaining = Duration - (DateTime.UtcNow - StartedAtUtc);
            return remaining < TimeSpan.Zero ? TimeSpan.Zero : remaining;
        }
    }
}

public interface ITrialManager : IDisposable
{
    TrialSession? StartTrial(string widgetId, string packId, TimeSpan? duration = null);
    bool IsInTrial(string widgetId);
    TimeSpan GetRemainingTime(string widgetId);
    event EventHandler<string>? TrialExpired;
}

public class TrialManager : ITrialManager
{
    private static readonly TimeSpan DefaultDuration = TimeSpan.FromMinutes(15);

    private readonly Dictionary<string, TrialSession> _sessions = new();
    private readonly object _gate = new();
    private readonly CancellationTokenSource _cts = new();
    private PeriodicTimer? _timer;

    public event EventHandler<string>? TrialExpired;

    public TrialSession? StartTrial(string widgetId, string packId, TimeSpan? duration = null)
    {
        var session = new TrialSession(widgetId, packId, DateTime.UtcNow, duration ?? DefaultDuration, false);
        lock (_gate)
        {
            _sessions[widgetId] = session;
            if (_timer is null)
            {
                _timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
                _ = TickAsync(_timer, _cts.Token);
            }
        }
        return session;
    }

    public bool IsInTrial(string widgetId)
    {
        lock (_gate)
        {
            return _sessions.TryGetValue(widgetId, out var s) && !s.IsExpired && s.RemainingTime > TimeSpan.Zero;
        }
    }

    public TimeSpan GetRemainingTime(string widgetId)
    {
        lock (_gate)
        {
            return _sessions.TryGetValue(widgetId, out var s) ? s.RemainingTime : TimeSpan.Zero;
        }
    }

    private async Task TickAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                List<string> expired;
                lock (_gate)
                {
                    expired = _sessions
                        .Where(kv => !kv.Value.IsExpired && kv.Value.RemainingTime <= TimeSpan.Zero)
                        .Select(kv => kv.Key)
                        .ToList();
                    foreach (var id in expired)
                    {
                        _sessions[id] = _sessions[id] with { IsExpired = true };
                    }
                }

                foreach (var id in expired)
                {
                    TrialExpired?.Invoke(this, id);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
        _timer?.Dispose();
    }
}
