namespace OmniWidget.Core.PowerAndPerformance;

public class GamingModeEventArgs : EventArgs
{
    public bool IsFullscreenAppActive { get; }
    public string ActiveProcessName { get; }

    public GamingModeEventArgs(bool isFullscreenAppActive, string activeProcessName = "")
    {
        IsFullscreenAppActive = isFullscreenAppActive;
        ActiveProcessName = activeProcessName;
    }
}

public interface IGamingModeService : IDisposable
{
    bool IsFullscreenAppActive { get; }
    event EventHandler<GamingModeEventArgs>? StateChanged;
    void StartMonitoring();
    void StopMonitoring();
}
