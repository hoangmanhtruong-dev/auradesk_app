using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.UI.ViewModels;

namespace OmniWidget.Packs.Productivity.ViewModels;

public partial class AppShortcutItem : ObservableObject
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    [ObservableProperty]
    private string _name = "";

    [ObservableProperty]
    private string _category = "All";

    [ObservableProperty]
    private string _glyph = "\uE71D";

    [ObservableProperty]
    private string _colorHex = "#0078D4";

    [ObservableProperty]
    private string _launchTarget = "";
}

public partial class AppDockWidgetViewModel : WidgetViewModelBase
{
    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private string _selectedCategory = "All";

    public ObservableCollection<string> Categories { get; } = new()
    {
        "All", "Work", "Media", "Games", "System"
    };

    public ObservableCollection<AppShortcutItem> AllApps { get; } = new();
    public ObservableCollection<AppShortcutItem> FilteredApps { get; } = new();

    public AppDockWidgetViewModel(IGamingModeService gamingModeService) : base(gamingModeService)
    {
        SeedDefaultApps();
        UpdateFilteredApps();
    }

    private void SeedDefaultApps()
    {
        AllApps.Add(new AppShortcutItem
        {
            Name = "Edge",
            Category = "Work",
            Glyph = "\uE774", // Globe
            ColorHex = "#0078D4",
            LaunchTarget = "msedge.exe"
        });

        AllApps.Add(new AppShortcutItem
        {
            Name = "Terminal",
            Category = "Work",
            Glyph = "\uE756", // Command prompt
            ColorHex = "#4EC9B0",
            LaunchTarget = "wt.exe"
        });

        AllApps.Add(new AppShortcutItem
        {
            Name = "Explorer",
            Category = "System",
            Glyph = "\uED25", // Folder
            ColorHex = "#FFA834",
            LaunchTarget = "explorer.exe"
        });

        AllApps.Add(new AppShortcutItem
        {
            Name = "Spotify",
            Category = "Media",
            Glyph = "\uE767", // Music
            ColorHex = "#1DB954",
            LaunchTarget = "spotify.exe"
        });

        AllApps.Add(new AppShortcutItem
        {
            Name = "Steam",
            Category = "Games",
            Glyph = "\uE7FC", // Game controller
            ColorHex = "#171A21",
            LaunchTarget = "steam.exe"
        });

        AllApps.Add(new AppShortcutItem
        {
            Name = "Settings",
            Category = "System",
            Glyph = "\uE713", // Cog
            ColorHex = "#8E8E93",
            LaunchTarget = "ms-settings:"
        });

        AllApps.Add(new AppShortcutItem
        {
            Name = "Calculator",
            Category = "Work",
            Glyph = "\uE8EF", // Calculator
            ColorHex = "#FF4359",
            LaunchTarget = "calc.exe"
        });

        AllApps.Add(new AppShortcutItem
        {
            Name = "Photos",
            Category = "Media",
            Glyph = "\uEB9F", // Photo
            ColorHex = "#00D2A0",
            LaunchTarget = "ms-photos:"
        });
    }

    partial void OnSearchTextChanged(string value) => UpdateFilteredApps();
    partial void OnSelectedCategoryChanged(string value) => UpdateFilteredApps();

    [RelayCommand]
    public void SelectCategory(string category)
    {
        if (string.IsNullOrEmpty(category)) return;
        SelectedCategory = category;
    }

    [RelayCommand]
    public void LaunchApp(AppShortcutItem app)
    {
        if (app == null || string.IsNullOrWhiteSpace(app.LaunchTarget)) return;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = app.LaunchTarget,
                UseShellExecute = true
            });
        }
        catch
        {
            // Fallback gracefully on uninstalled target
        }
    }

    private void UpdateFilteredApps()
    {
        FilteredApps.Clear();
        var query = SearchText?.Trim() ?? string.Empty;

        var matches = AllApps.Where(a =>
        {
            bool matchCategory = SelectedCategory == "All" || string.Equals(a.Category, SelectedCategory, StringComparison.OrdinalIgnoreCase);
            bool matchQuery = string.IsNullOrEmpty(query) || a.Name.Contains(query, StringComparison.OrdinalIgnoreCase);
            return matchCategory && matchQuery;
        });

        foreach (var app in matches)
        {
            FilteredApps.Add(app);
        }
    }

    protected override void OnFrozen()
    {
        // 0% CPU on gaming mode
    }

    protected override void OnUnfrozen()
    {
    }
}
