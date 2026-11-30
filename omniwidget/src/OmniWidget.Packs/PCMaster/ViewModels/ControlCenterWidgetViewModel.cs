using System;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.UI.ViewModels;

namespace OmniWidget.Packs.PCMaster.ViewModels;

public partial class AudioDeviceItem : ObservableObject
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    [ObservableProperty]
    private string _name = "";

    [ObservableProperty]
    private string _iconGlyph = "\uE7F6";

    [ObservableProperty]
    private bool _isActive;
}

public partial class ControlCenterWidgetViewModel : WidgetViewModelBase
{
    public ObservableCollection<AudioDeviceItem> Devices { get; } = new();

    [ObservableProperty]
    private AudioDeviceItem? _selectedDevice;

    [ObservableProperty]
    private int _volume = 65;

    [ObservableProperty]
    private string _volumeText = "65%";

    [ObservableProperty]
    private bool _isMuted = false;

    [ObservableProperty]
    private int _brightness = 85;

    [ObservableProperty]
    private bool _isHdrEnabled = true;

    [ObservableProperty]
    private string _displayLabel = "Display 1 · 4K HDR";

    public ControlCenterWidgetViewModel(IGamingModeService gamingModeService) : base(gamingModeService)
    {
        InitializeDevices();
    }

    private void InitializeDevices()
    {
        var headphones = new AudioDeviceItem
        {
            Name = "Headphones",
            IconGlyph = "\uE7F6",
            IsActive = true
        };

        var speakers = new AudioDeviceItem
        {
            Name = "Speakers",
            IconGlyph = "\uE767",
            IsActive = false
        };

        var digital = new AudioDeviceItem
        {
            Name = "Realtek Audio",
            IconGlyph = "\uE8D6",
            IsActive = false
        };

        Devices.Add(headphones);
        Devices.Add(speakers);
        Devices.Add(digital);

        SelectedDevice = headphones;
    }

    partial void OnVolumeChanged(int value)
    {
        VolumeText = $"{value}%";
    }

    [RelayCommand]
    public void SelectDevice(AudioDeviceItem device)
    {
        if (device == null) return;

        foreach (var d in Devices)
        {
            d.IsActive = (d == device);
        }

        SelectedDevice = device;
    }

    [RelayCommand]
    public void ToggleMute()
    {
        IsMuted = !IsMuted;
    }

    [RelayCommand]
    public void ToggleHdr()
    {
        IsHdrEnabled = !IsHdrEnabled;
        DisplayLabel = IsHdrEnabled ? "Display 1 · 4K HDR" : "Display 1 · 4K SDR";
    }

    protected override void OnFrozen()
    {
        // 0% CPU on gaming mode: freeze core audio polling
    }

    protected override void OnUnfrozen()
    {
    }
}
