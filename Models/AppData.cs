using System.Collections.Generic;

namespace ZhaoxiCalendar.Models;

public sealed class AppData
{
    public List<CalendarEvent> Events { get; set; } = new();

    public AppSettings Settings { get; set; } = new();
}
