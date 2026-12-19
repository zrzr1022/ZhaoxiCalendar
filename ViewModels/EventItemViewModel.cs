using System;
using System.Windows;
using System.Windows.Media;
using ZhaoxiCalendar.Models;
using ZhaoxiCalendar.Services;

namespace ZhaoxiCalendar.ViewModels;

public sealed class EventItemViewModel
{
    public EventItemViewModel(CalendarEvent item, bool showDateHeader = false, string dateHeaderText = "", bool highlightHeader = false)
    {
        var palette = EventPalette.Get(item.ColorKey);
        Model = item;
        Id = item.Id;
        Date = item.Date.Date;
        Title = item.Title;
        TimeText = item.Time.HasValue ? item.Time.Value.ToString(@"hh\:mm") : "全天";
        Notes = item.Notes.Trim();
        HasNotes = Notes.Length > 0;
        IsCompleted = item.IsCompleted;
        ReminderText = item.Reminder == ReminderOption.None ? string.Empty : ReminderCalculator.LabelFor(item.Reminder, item.IsAllDay);
        HasReminder = ReminderText.Length > 0;
        AccentBrush = palette.Accent;
        SoftBrush = palette.Soft;
        TitleBrush = item.IsCompleted ? UiBrushes.Muted : UiBrushes.Ink;
        TitleDecorations = item.IsCompleted ? TextDecorations.Strikethrough : null;
        ShowDateHeader = showDateHeader;
        DateHeaderText = dateHeaderText;
        DateHeaderBrush = highlightHeader ? UiBrushes.AccentDark : UiBrushes.Ink;
        HeaderDotBrush = highlightHeader ? UiBrushes.Accent : UiBrushes.Faint;
        CardOpacity = item.IsCompleted ? 0.76 : 1.0;
    }

    public CalendarEvent Model { get; }

    public Guid Id { get; }

    public DateTime Date { get; }

    public string Title { get; }

    public string TimeText { get; }

    public string Notes { get; }

    public bool HasNotes { get; }

    public bool IsCompleted { get; }

    public bool HasReminder { get; }

    public string ReminderText { get; }

    public Brush AccentBrush { get; }

    public Brush SoftBrush { get; }

    public Brush TitleBrush { get; }

    public TextDecorationCollection? TitleDecorations { get; }

    public double CardOpacity { get; }

    public bool ShowDateHeader { get; }

    public string DateHeaderText { get; }

    public Brush DateHeaderBrush { get; }

    public Brush HeaderDotBrush { get; }

    public Visibility NotesVisibility => HasNotes ? Visibility.Visible : Visibility.Collapsed;

    public Visibility ReminderVisibility => HasReminder ? Visibility.Visible : Visibility.Collapsed;

    public Visibility HeaderVisibility => ShowDateHeader ? Visibility.Visible : Visibility.Collapsed;
}
