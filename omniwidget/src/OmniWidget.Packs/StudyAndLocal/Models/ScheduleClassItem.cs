using System;
using System.Text.Json.Serialization;

namespace OmniWidget.Packs.StudyAndLocal.Models;

public class ScheduleClassItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public DayOfWeek DayOfWeek { get; set; }
    public string SubjectName { get; set; } = "";
    public string Room { get; set; } = "";
    public string Lecturer { get; set; } = "";
    public string StartTime { get; set; } = "07:30"; // HH:mm
    public string EndTime { get; set; } = "09:30";   // HH:mm
    public string Note { get; set; } = "";

    [JsonIgnore]
    public bool IsOngoing { get; set; }

    [JsonIgnore]
    public bool IsNextUpcoming { get; set; }

    [JsonIgnore]
    public string StatusBadge { get; set; } = "";

    [JsonIgnore]
    public bool HasStatusBadge => !string.IsNullOrWhiteSpace(StatusBadge);

    [JsonIgnore]
    public string BadgeBackground => IsOngoing 
        ? "#2500E5FF" 
        : (IsNextUpcoming ? "#25FFB300" : "#15FFFFFF");

    [JsonIgnore]
    public string BadgeForeground => IsOngoing 
        ? "#00E5FF" 
        : (IsNextUpcoming ? "#FFB300" : "#88FFFFFF");

    [JsonIgnore]
    public string CardBorderBrush => IsOngoing 
        ? "#5500E5FF" 
        : (IsNextUpcoming ? "#40FFB300" : "#25FFFFFF");

    [JsonIgnore]
    public string CardBackground => IsOngoing 
        ? "#2200E5FF" 
        : "#1C1E2A";

    [JsonIgnore]
    public string FormattedTimeSlot => $"{StartTime} - {EndTime}";

    [JsonIgnore]
    public string DetailsFormatted => string.IsNullOrWhiteSpace(Lecturer) 
        ? $"Phòng {Room}" 
        : $"Phòng {Room} • {Lecturer}";
}
