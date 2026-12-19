namespace ZhaoxiCalendar.Models;

public sealed class AppSettings
{
    public bool PinOnTop { get; set; }

    public bool CloseToTray { get; set; } = true;

    public bool StartWithWindows { get; set; }

    public bool ReminderSound { get; set; } = true;

    public double? Left { get; set; }

    public double? Top { get; set; }

    public double? Width { get; set; }

    public double? Height { get; set; }
}
