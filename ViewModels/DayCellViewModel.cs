using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace ZhaoxiCalendar.ViewModels;

public sealed class DayCellViewModel
{
    public DayCellViewModel(
        DateTime date,
        bool isToday,
        bool isCurrentMonth,
        bool isSelected,
        IReadOnlyList<EventChipViewModel> events,
        int moreCount)
    {
        Date = date.Date;
        IsToday = isToday;
        IsCurrentMonth = isCurrentMonth;
        IsSelected = isSelected;
        IsWeekend = Date.DayOfWeek == DayOfWeek.Saturday || Date.DayOfWeek == DayOfWeek.Sunday;
        DayText = Date.Day.ToString();
        Events = events;
        MoreCount = moreCount;

        if (isSelected)
        {
            CellBackground = UiBrushes.SelectedCell;
            CellBorderBrush = UiBrushes.SelectedBorder;
            CellBorderThickness = new Thickness(1.4);
        }
        else if (isToday)
        {
            CellBackground = UiBrushes.TodayCell;
            CellBorderBrush = UiBrushes.TodayBorder;
            CellBorderThickness = new Thickness(1);
        }
        else if (isCurrentMonth)
        {
            CellBackground = UiBrushes.NormalCell;
            CellBorderBrush = UiBrushes.NormalBorder;
            CellBorderThickness = new Thickness(1);
        }
        else
        {
            CellBackground = UiBrushes.AdjacentCell;
            CellBorderBrush = UiBrushes.Transparent;
            CellBorderThickness = new Thickness(1);
        }

        if (isToday)
        {
            DateBadgeBackground = UiBrushes.Accent;
            DateForeground = UiBrushes.White;
        }
        else
        {
            DateBadgeBackground = UiBrushes.Transparent;
            DateForeground = !isCurrentMonth
                ? UiBrushes.OtherDate
                : isSelected
                    ? UiBrushes.AccentDark
                    : IsWeekend
                        ? UiBrushes.WeekendDate
                        : UiBrushes.Ink;
        }

        var weekday = Date.DayOfWeek switch
        {
            DayOfWeek.Monday => "周一",
            DayOfWeek.Tuesday => "周二",
            DayOfWeek.Wednesday => "周三",
            DayOfWeek.Thursday => "周四",
            DayOfWeek.Friday => "周五",
            DayOfWeek.Saturday => "周六",
            _ => "周日"
        };
        AccessibleLabel = $"{(isToday ? "今天，" : string.Empty)}{Date.Year}年{Date.Month}月{Date.Day}日，{weekday}，{events.Count + moreCount} 项安排";
    }

    public DateTime Date { get; }

    public string DayText { get; }

    public bool IsToday { get; }

    public bool IsCurrentMonth { get; }

    public bool IsWeekend { get; }

    public bool IsSelected { get; }

    public int MoreCount { get; }

    public bool HasMore => MoreCount > 0;

    public string MoreText => MoreCount > 0 ? $" +{MoreCount}" : string.Empty;

    public IReadOnlyList<EventChipViewModel> Events { get; }

    public Brush CellBackground { get; }

    public Brush CellBorderBrush { get; }

    public Thickness CellBorderThickness { get; }

    public Brush DateBadgeBackground { get; }

    public Brush DateForeground { get; }

    public string AccessibleLabel { get; }
}
