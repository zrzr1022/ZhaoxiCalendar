using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using ZhaoxiCalendar.Models;
using ZhaoxiCalendar.Services;

namespace ZhaoxiCalendar.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private static readonly string[] MonthNames =
    {
        "一月", "二月", "三月", "四月", "五月", "六月",
        "七月", "八月", "九月", "十月", "十一月", "十二月"
    };

    private readonly List<CalendarEvent> _events;
    private DateTime _today;
    private DateTime _selectedDate;
    private DateTime _displayMonth;
    private bool _isDayMode = true;
    private string _saveStatusText = "日程仅保存在本机";

    public MainViewModel(List<CalendarEvent> events)
    {
        _events = events;
        _today = DateTime.Today;
        _selectedDate = _today;
        _displayMonth = new DateTime(_today.Year, _today.Month, 1);
        RefreshAll();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<DayCellViewModel> Days { get; } = new();

    public ObservableCollection<EventItemViewModel> SelectedEvents { get; } = new();

    public ObservableCollection<EventItemViewModel> UpcomingEvents { get; } = new();

    public DateTime SelectedDate => _selectedDate;

    public DateTime DisplayMonth => _displayMonth;

    public string MonthTitle => MonthNames[_displayMonth.Month - 1];

    public string YearTitle => _displayMonth.Year.ToString();

    public string WeekNumberText => $"第 {ISOWeek.GetWeekOfYear(_selectedDate)} 周";

    public string TodayLabel => $"今天 · {_today.Month}月{_today.Day}日 {ShortWeekday(_today)}";

    public string SelectedDateTitle => $"{_selectedDate.Month}月{_selectedDate.Day}日";

    public string SelectedSubtitle
    {
        get
        {
            var delta = (_selectedDate.Date - _today.Date).Days;
            var relative = delta switch
            {
                0 => "今天",
                1 => "明天",
                -1 => "昨天",
                > 1 => $"还有 {delta} 天",
                _ => $"已过去 {-delta} 天"
            };
            return $"{FullWeekday(_selectedDate)} · {relative} · 第 {_selectedDate.DayOfYear} 天";
        }
    }

    public string SelectedSummary
    {
        get
        {
            var total = SelectedEvents.Count;
            if (total == 0)
            {
                return string.Empty;
            }

            var done = SelectedEvents.Count(x => x.IsCompleted);
            return $"{total} 项计划 · 已完成 {done} 项";
        }
    }

    public string SelectedProgressText
    {
        get
        {
            var total = SelectedEvents.Count;
            return total == 0 ? string.Empty : $"{Math.Round(100.0 * SelectedEvents.Count(x => x.IsCompleted) / total)}%";
        }
    }

    public double SelectedProgress
    {
        get
        {
            var total = SelectedEvents.Count;
            return total == 0 ? 0 : 100.0 * SelectedEvents.Count(x => x.IsCompleted) / total;
        }
    }

    public bool HasSelectedEvents => SelectedEvents.Count > 0;

    public bool IsSelectedEmpty => !HasSelectedEvents;

    public bool IsAgendaEmpty => UpcomingEvents.Count == 0;

    public string AgendaSubtitle => UpcomingEvents.Count == 0
        ? "今天起，还没有待办的安排"
        : $"今天起 · {UpcomingEvents.Count} 项未完成安排";

    public string AgendaTabTitle => UpcomingEvents.Count == 0 ? "未来日程" : $"未来日程 · {UpcomingEvents.Count}";

    public bool IsDayMode
    {
        get => _isDayMode;
        private set
        {
            if (_isDayMode == value)
            {
                return;
            }

            _isDayMode = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsAgendaMode));
        }
    }

    public bool IsAgendaMode => !IsDayMode;

    public string SaveStatusText
    {
        get => _saveStatusText;
        private set
        {
            if (_saveStatusText == value)
            {
                return;
            }

            _saveStatusText = value;
            OnPropertyChanged();
        }
    }

    public CalendarEvent? FindEvent(Guid id) => _events.FirstOrDefault(x => x.Id == id);

    public void SelectDate(DateTime date)
    {
        date = date.Date;
        _displayMonth = new DateTime(date.Year, date.Month, 1);
        _selectedDate = date;
        _isDayMode = true;
        OnPropertyChanged(nameof(IsDayMode));
        OnPropertyChanged(nameof(IsAgendaMode));
        RefreshAll();
    }

    public void GoToday()
    {
        SelectDate(_today);
    }

    public void NavigateMonth(int delta)
    {
        var target = _displayMonth.AddMonths(delta);
        DateTime newSelected;
        if (target.Year == _today.Year && target.Month == _today.Month)
        {
            newSelected = _today;
        }
        else
        {
            var day = Math.Min(_selectedDate.Day, DateTime.DaysInMonth(target.Year, target.Month));
            newSelected = new DateTime(target.Year, target.Month, day);
        }

        _displayMonth = target;
        _selectedDate = newSelected;
        RefreshAll();
    }

    public void ShowDayMode()
    {
        IsDayMode = true;
        OnPropertyChanged(nameof(IsAgendaMode));
    }

    public void ShowAgendaMode()
    {
        IsDayMode = false;
        OnPropertyChanged(nameof(IsAgendaMode));
    }

    public void UpsertEvent(CalendarEvent item)
    {
        item.Date = item.Date.Date;
        var index = _events.FindIndex(x => x.Id == item.Id);
        if (index >= 0)
        {
            _events[index] = item;
        }
        else
        {
            _events.Add(item);
        }

        _selectedDate = item.Date;
        _displayMonth = new DateTime(item.Date.Year, item.Date.Month, 1);
        SetDayModeSilently(true);
        RefreshAll();
    }

    public bool DeleteEvent(Guid id)
    {
        var item = FindEvent(id);
        if (item is null)
        {
            return false;
        }

        _events.Remove(item);
        RefreshAll();
        return true;
    }

    public bool ToggleCompleted(Guid id)
    {
        var item = FindEvent(id);
        if (item is null)
        {
            return false;
        }

        item.IsCompleted = !item.IsCompleted;
        item.UpdatedAt = DateTime.Now;
        RefreshAll();
        return true;
    }

    public List<CalendarEvent> CollectDueReminders(DateTime now, out bool anyChanged)
    {
        var due = new List<CalendarEvent>();
        anyChanged = false;

        foreach (var item in _events)
        {
            if (item.ReminderSent || !item.ReminderAt.HasValue || item.ReminderAt.Value > now)
            {
                continue;
            }

            item.ReminderSent = true;
            anyChanged = true;

            if (!item.IsCompleted && item.ReminderAt.Value >= now.AddHours(-12))
            {
                due.Add(item);
            }
        }

        if (anyChanged)
        {
            RefreshAll();
        }

        return due.OrderBy(x => x.ReminderAt).ToList();
    }

    public bool CheckDayRollover()
    {
        var today = DateTime.Today;
        if (today == _today)
        {
            return false;
        }

        var wasViewingToday = _selectedDate.Date == _today.Date;
        _today = today;
        if (wasViewingToday)
        {
            _selectedDate = today;
            _displayMonth = new DateTime(today.Year, today.Month, 1);
        }

        RefreshAll();
        return true;
    }

    public void MarkSaved(DateTime savedAt)
    {
        SaveStatusText = $"已自动保存到本机 · {savedAt:HH:mm}";
    }

    public void RefreshAll()
    {
        BuildCalendar();
        BuildSelectedEvents();
        BuildUpcoming();

        OnPropertyChanged(nameof(MonthTitle));
        OnPropertyChanged(nameof(YearTitle));
        OnPropertyChanged(nameof(WeekNumberText));
        OnPropertyChanged(nameof(TodayLabel));
        OnPropertyChanged(nameof(SelectedDateTitle));
        OnPropertyChanged(nameof(SelectedSubtitle));
        OnPropertyChanged(nameof(SelectedSummary));
        OnPropertyChanged(nameof(SelectedProgressText));
        OnPropertyChanged(nameof(SelectedProgress));
        OnPropertyChanged(nameof(HasSelectedEvents));
        OnPropertyChanged(nameof(IsSelectedEmpty));
        OnPropertyChanged(nameof(IsAgendaEmpty));
        OnPropertyChanged(nameof(AgendaSubtitle));
        OnPropertyChanged(nameof(AgendaTabTitle));
    }

    private void BuildCalendar()
    {
        Days.Clear();
        var first = new DateTime(_displayMonth.Year, _displayMonth.Month, 1);
        var offset = ((int)first.DayOfWeek + 6) % 7;
        var start = first.AddDays(-offset);

        for (var i = 0; i < 42; i++)
        {
            var date = start.AddDays(i);
            var dayEvents = EventsForDate(date);
            var chips = dayEvents.Take(2).Select(x => new EventChipViewModel(x)).ToList();
            Days.Add(new DayCellViewModel(
                date,
                date.Date == _today.Date,
                date.Month == _displayMonth.Month && date.Year == _displayMonth.Year,
                date.Date == _selectedDate.Date,
                chips,
                Math.Max(0, dayEvents.Count - chips.Count)));
        }
    }

    private void BuildSelectedEvents()
    {
        SelectedEvents.Clear();
        foreach (var item in EventsForDate(_selectedDate))
        {
            SelectedEvents.Add(new EventItemViewModel(item));
        }
    }

    private void BuildUpcoming()
    {
        UpcomingEvents.Clear();
        var upcoming = _events
            .Where(x => !x.IsCompleted && x.Date.Date >= _today.Date)
            .OrderBy(x => x.SortTime)
            .ThenBy(x => x.CreatedAt)
            .ToList();

        DateTime? lastDate = null;
        foreach (var item in upcoming)
        {
            var showHeader = lastDate != item.Date.Date;
            var header = showHeader ? BuildDateHeader(item.Date.Date) : string.Empty;
            UpcomingEvents.Add(new EventItemViewModel(item, showHeader, header, highlightHeader: (item.Date.Date - _today.Date).Days <= 1));
            lastDate = item.Date.Date;
        }
    }

    private List<CalendarEvent> EventsForDate(DateTime date)
    {
        return _events
            .Where(x => x.Date.Date == date.Date)
            .OrderBy(x => x.Time.HasValue ? 1 : 0)
            .ThenBy(x => x.Time ?? TimeSpan.Zero)
            .ThenBy(x => x.CreatedAt)
            .ToList();
    }

    private string BuildDateHeader(DateTime date)
    {
        var delta = (date.Date - _today.Date).Days;
        var prefix = delta switch
        {
            0 => "今天 · ",
            1 => "明天 · ",
            _ => string.Empty
        };
        var yearPrefix = date.Year != _today.Year ? $"{date.Year}年" : string.Empty;
        return $"{prefix}{yearPrefix}{date.Month}月{date.Day}日 {ShortWeekday(date)}";
    }

    private static string ShortWeekday(DateTime date)
    {
        return date.DayOfWeek switch
        {
            DayOfWeek.Monday => "周一",
            DayOfWeek.Tuesday => "周二",
            DayOfWeek.Wednesday => "周三",
            DayOfWeek.Thursday => "周四",
            DayOfWeek.Friday => "周五",
            DayOfWeek.Saturday => "周六",
            _ => "周日"
        };
    }

    private static string FullWeekday(DateTime date)
    {
        return date.DayOfWeek switch
        {
            DayOfWeek.Monday => "星期一",
            DayOfWeek.Tuesday => "星期二",
            DayOfWeek.Wednesday => "星期三",
            DayOfWeek.Thursday => "星期四",
            DayOfWeek.Friday => "星期五",
            DayOfWeek.Saturday => "星期六",
            _ => "星期日"
        };
    }

    private void SetDayModeSilently(bool value)
    {
        if (_isDayMode != value)
        {
            _isDayMode = value;
            OnPropertyChanged(nameof(IsDayMode));
            OnPropertyChanged(nameof(IsAgendaMode));
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
