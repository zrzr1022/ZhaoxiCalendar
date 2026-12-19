using System;
using System.Text.Json.Serialization;

namespace ZhaoxiCalendar.Models;

public sealed class CalendarEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Title { get; set; } = string.Empty;

    /// <summary>The local calendar date. The time-of-day component is always midnight.</summary>
    public DateTime Date { get; set; } = DateTime.Today;

    /// <summary>Null means an all-day event.</summary>
    public TimeSpan? Time { get; set; }

    public string Notes { get; set; } = string.Empty;

    public string ColorKey { get; set; } = "coral";

    public bool IsCompleted { get; set; }

    public ReminderOption Reminder { get; set; } = ReminderOption.None;

    public DateTime? ReminderAt { get; set; }

    public bool ReminderSent { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    [JsonIgnore]
    public bool IsAllDay => !Time.HasValue;

    [JsonIgnore]
    public DateTime SortTime => Date.Date + (Time ?? TimeSpan.Zero);

    public CalendarEvent Clone() => new()
    {
        Id = Id,
        Title = Title,
        Date = Date,
        Time = Time,
        Notes = Notes,
        ColorKey = ColorKey,
        IsCompleted = IsCompleted,
        Reminder = Reminder,
        ReminderAt = ReminderAt,
        ReminderSent = ReminderSent,
        CreatedAt = CreatedAt,
        UpdatedAt = UpdatedAt
    };
}
