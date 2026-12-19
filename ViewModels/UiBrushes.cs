using System.Windows.Media;

namespace ZhaoxiCalendar.ViewModels;

public static class UiBrushes
{
    public static readonly Brush Ink = Make("#2B3733");
    public static readonly Brush Muted = Make("#7C837D");
    public static readonly Brush Faint = Make("#9D9E97");
    public static readonly Brush Accent = Make("#C96A4D");
    public static readonly Brush AccentDark = Make("#A55037");
    public static readonly Brush AccentSoft = Make("#F7E5DA");
    public static readonly Brush TodayCell = Make("#FAF2EA");
    public static readonly Brush TodayBorder = Make("#EFD7C7");
    public static readonly Brush SelectedCell = Make("#FBF0E7");
    public static readonly Brush SelectedBorder = Make("#DB9A7E");
    public static readonly Brush NormalCell = Make("#FFFDF9");
    public static readonly Brush NormalBorder = Make("#EFE7DC");
    public static readonly Brush AdjacentCell = Make("#F9F5EF");
    public static readonly Brush Transparent = Make("#00000000");
    public static readonly Brush OtherDate = Make("#B4B1A9");
    public static readonly Brush WeekendDate = Make("#BC7159");
    public static readonly Brush White = Make("#FFFFFF");
    public static readonly Brush ChipDone = Make("#8A8E87");

    public static Brush Make(string hex)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
