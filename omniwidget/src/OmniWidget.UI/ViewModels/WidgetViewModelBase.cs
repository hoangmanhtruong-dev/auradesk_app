using CommunityToolkit.Mvvm.ComponentModel;
using OmniWidget.Core.PowerAndPerformance;

namespace OmniWidget.UI.ViewModels;

public abstract class WidgetViewModelBase : ObservableObject, IDisposable
{
    private readonly IGamingModeService _gamingModeService;
    private bool _isFrozen;
    private bool _isDisposed;

    public bool IsFrozen
    {
        get => _isFrozen;
        private set => SetProperty(ref _isFrozen, value);
    }

    protected WidgetViewModelBase(IGamingModeService gamingModeService)
    {
        _gamingModeService = gamingModeService;
        _gamingModeService.StateChanged += OnGamingModeStateChanged;
    }

    private void OnGamingModeStateChanged(object? sender, GamingModeEventArgs e)
    {
        if (e.IsFullscreenAppActive)
        {
            Freeze();
        }
        else
        {
            Unfreeze();
        }
    }

    public void Freeze()
    {
        if (IsFrozen) return;
        IsFrozen = true;
        OnFrozen();
    }

    public void Unfreeze()
    {
        if (!IsFrozen) return;
        IsFrozen = false;
        OnUnfrozen();
    }

    /// <summary>
    /// Được gọi khi game hoặc app toàn màn hình chạy: ngắt toàn bộ timer/animation về 0% CPU
    /// </summary>
    protected abstract void OnFrozen();

    /// <summary>
    /// Được gọi khi thoát game: khôi phục hoạt động bình thường
    /// </summary>
    protected abstract void OnUnfrozen();

    public virtual void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;
        _gamingModeService.StateChanged -= OnGamingModeStateChanged;
        GC.SuppressFinalize(this);
    }
}
