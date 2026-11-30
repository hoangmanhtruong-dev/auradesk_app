using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.UI.ViewModels;

namespace OmniWidget.Packs.PCMaster.ViewModels;

public partial class MusicTrackItem : ObservableObject
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    [ObservableProperty]
    private string _title = "";

    [ObservableProperty]
    private string _artist = "";

    [ObservableProperty]
    private string _coverColorHex = "#FF4359";

    [ObservableProperty]
    private int _durationSeconds = 215;
}

public partial class MusicCoverflowWidgetViewModel : WidgetViewModelBase
{
    public ObservableCollection<MusicTrackItem> Tracks { get; } = new();

    [ObservableProperty]
    private int _currentTrackIndex = 0;

    [ObservableProperty]
    private MusicTrackItem _currentTrack = null!;

    [ObservableProperty]
    private MusicTrackItem _previousTrack = null!;

    [ObservableProperty]
    private MusicTrackItem _nextTrack = null!;

    [ObservableProperty]
    private bool _isPlaying = true;

    [ObservableProperty]
    private int _positionSeconds = 48;

    [ObservableProperty]
    private string _positionText = "0:48";

    [ObservableProperty]
    private string _durationText = "3:35";

    [ObservableProperty]
    private double _progressPercentage = 22.3;

    private PeriodicTimer? _progressTimer;
    private CancellationTokenSource? _cts;

    public MusicCoverflowWidgetViewModel(IGamingModeService gamingModeService) : base(gamingModeService)
    {
        InitializePlaylist();
        UpdateCurrentTracks();
        StartProgressTimer();
    }

    private void InitializePlaylist()
    {
        Tracks.Add(new MusicTrackItem
        {
            Title = "Starboy (feat. Daft Punk)",
            Artist = "The Weeknd",
            CoverColorHex = "#FF4359",
            DurationSeconds = 230
        });

        Tracks.Add(new MusicTrackItem
        {
            Title = "Midnight City",
            Artist = "M83",
            CoverColorHex = "#7C9CFF",
            DurationSeconds = 244
        });

        Tracks.Add(new MusicTrackItem
        {
            Title = "Resonance",
            Artist = "HOME",
            CoverColorHex = "#FFA834",
            DurationSeconds = 212
        });

        Tracks.Add(new MusicTrackItem
        {
            Title = "Nightcall",
            Artist = "Kavinsky",
            CoverColorHex = "#00D2A0",
            DurationSeconds = 259
        });
    }

    private void UpdateCurrentTracks()
    {
        if (Tracks.Count == 0) return;

        CurrentTrack = Tracks[CurrentTrackIndex];

        int prevIndex = (CurrentTrackIndex - 1 + Tracks.Count) % Tracks.Count;
        PreviousTrack = Tracks[prevIndex];

        int nextIndex = (CurrentTrackIndex + 1) % Tracks.Count;
        NextTrack = Tracks[nextIndex];

        UpdateProgressStrings();
    }

    private void UpdateProgressStrings()
    {
        if (CurrentTrack == null) return;
        int pos = Math.Clamp(PositionSeconds, 0, CurrentTrack.DurationSeconds);
        PositionText = $"{pos / 60}:{pos % 60:D2}";
        DurationText = $"{CurrentTrack.DurationSeconds / 60}:{CurrentTrack.DurationSeconds % 60:D2}";
        ProgressPercentage = CurrentTrack.DurationSeconds > 0
            ? (double)pos / CurrentTrack.DurationSeconds * 100.0
            : 0.0;
    }

    [RelayCommand]
    public void TogglePlayPause()
    {
        IsPlaying = !IsPlaying;
    }

    [RelayCommand]
    public void SkipNext()
    {
        if (Tracks.Count == 0) return;
        CurrentTrackIndex = (CurrentTrackIndex + 1) % Tracks.Count;
        PositionSeconds = 0;
        UpdateCurrentTracks();
    }

    [RelayCommand]
    public void SkipPrevious()
    {
        if (Tracks.Count == 0) return;
        CurrentTrackIndex = (CurrentTrackIndex - 1 + Tracks.Count) % Tracks.Count;
        PositionSeconds = 0;
        UpdateCurrentTracks();
    }

    private void StartProgressTimer()
    {
        if (IsFrozen) return;

        _cts = new CancellationTokenSource();
        _progressTimer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        _ = RunProgressLoopAsync(_progressTimer, _cts.Token);
    }

    private void StopProgressTimer()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        _progressTimer?.Dispose();
        _progressTimer = null;
    }

    private async Task RunProgressLoopAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                if (IsPlaying && CurrentTrack != null)
                {
                    PositionSeconds++;
                    if (PositionSeconds >= CurrentTrack.DurationSeconds)
                    {
                        SkipNext();
                    }
                    else
                    {
                        UpdateProgressStrings();
                    }
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    protected override void OnFrozen()
    {
        // 0% CPU Gaming Mode requirement
        StopProgressTimer();
    }

    protected override void OnUnfrozen()
    {
        UpdateProgressStrings();
        StartProgressTimer();
    }

    public override void Dispose()
    {
        StopProgressTimer();
        base.Dispose();
    }
}
