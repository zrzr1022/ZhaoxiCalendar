using System.Windows;
using System.Windows.Media;
using ZhaoxiCalendar.Models;

namespace ZhaoxiCalendar.ViewModels;

public sealed class EventChipViewModel
{
    public EventChipViewModel(CalendarEvent item)
    {
        var palette = EventPalette.Get(item.ColorKey);
        var prefix = item.Time.HasValue ? item.Time.Value.ToString(@"hh\:mm") + " " : string.Empty;
        Label = prefix + item.Title;
        SoftBrush = palette.Soft;
        TextBrush = item.IsCompleted ? UiBrushes.ChipDone : palette.Text;
        DotBrush = item.IsCompleted ? UiBrushes.ChipDone : palette.Accent;
        Opacity = item.IsCompleted ? 0.68 : 1.0;
        Decorations = item.IsCompleted ? TextDecorations.Strikethrough : null;
    }

    public string Label { get; }

    public Brush SoftBrush { get; }

    public Brush TextBrush { get; }

    public Brush DotBrush { get; }

    public double Opacity { get; }

    public TextDecorationCollection? Decorations { get; }
}
