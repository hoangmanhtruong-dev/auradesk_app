using System;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OmniWidget.Core.PowerAndPerformance;
using OmniWidget.UI.ViewModels;

namespace OmniWidget.Packs.Base.ViewModels;

public partial class StickyNoteCard : ObservableObject
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    [ObservableProperty]
    private string _title = "";

    [ObservableProperty]
    private string _content = "";

    [ObservableProperty]
    private string _colorHex = "#00D2A0"; // Mint default

    [ObservableProperty]
    private DateTime _timestamp = DateTime.Now;
}

public partial class StickyNotesWidgetViewModel : WidgetViewModelBase
{
    [ObservableProperty]
    private string _searchQuery = "";

    [ObservableProperty]
    private string _notesCountText = "3 notes";

    public ObservableCollection<StickyNoteCard> AllNotes { get; } = new();
    public ObservableCollection<StickyNoteCard> FilteredNotes { get; } = new();

    private static readonly string[] Palette = new[]
    {
        "#00D2A0", // Lumen Mint
        "#FFA834", // Lumen Amber/Sun
        "#FF4359", // Lumen Coral
        "#7C9CFF", // Lumen Cobalt
        "#A855F7"  // Lumen Violet
    };

    private int _paletteIndex = 0;

    public StickyNotesWidgetViewModel(IGamingModeService gamingModeService) : base(gamingModeService)
    {
        // Seed initial notes
        AddInitialNotes();
        UpdateFilter();
    }

    private void AddInitialNotes()
    {
        AllNotes.Add(new StickyNoteCard
        {
            Title = "Sprint Planning",
            Content = "Review Lumen frosted glass UI and bento grid layout",
            ColorHex = "#00D2A0",
            Timestamp = DateTime.Now.AddHours(-2)
        });

        AllNotes.Add(new StickyNoteCard
        {
            Title = "Shopping List",
            Content = "Mechanical keyboard switches, USB-C desk dock",
            ColorHex = "#FFA834",
            Timestamp = DateTime.Now.AddHours(-5)
        });

        AllNotes.Add(new StickyNoteCard
        {
            Title = "Design Tokens",
            Content = "Specular 1px border gradient (35% -> 10% opacity)",
            ColorHex = "#FF4359",
            Timestamp = DateTime.Now.AddDays(-1)
        });
    }

    partial void OnSearchQueryChanged(string value)
    {
        UpdateFilter();
    }

    [RelayCommand]
    public void AddNote()
    {
        var color = Palette[_paletteIndex % Palette.Length];
        _paletteIndex++;

        var newNote = new StickyNoteCard
        {
            Title = $"Note #{AllNotes.Count + 1}",
            Content = "Ghi chú mới trên Desktop...",
            ColorHex = color,
            Timestamp = DateTime.Now
        };

        AllNotes.Insert(0, newNote);
        UpdateFilter();
    }

    [RelayCommand]
    public void DeleteNote(StickyNoteCard note)
    {
        if (note == null) return;
        AllNotes.Remove(note);
        UpdateFilter();
    }

    [RelayCommand]
    public void OpenFolder()
    {
        // Safe trigger - noop or explorer trigger
    }

    private void UpdateFilter()
    {
        FilteredNotes.Clear();
        var query = SearchQuery?.Trim() ?? string.Empty;

        var matches = string.IsNullOrEmpty(query)
            ? AllNotes
            : AllNotes.Where(n =>
                n.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                n.Content.Contains(query, StringComparison.OrdinalIgnoreCase));

        foreach (var note in matches)
        {
            FilteredNotes.Add(note);
        }

        NotesCountText = $"{AllNotes.Count} notes";
    }

    protected override void OnFrozen()
    {
        // Zero-impact desktop: no background work
    }

    protected override void OnUnfrozen()
    {
        // No-op
    }
}
