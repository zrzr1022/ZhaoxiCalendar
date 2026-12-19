using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ZhaoxiCalendar.Models;
using ZhaoxiCalendar.Services;
using ZhaoxiCalendar.ViewModels;

namespace ZhaoxiCalendar.SmokeTests;

internal static class Program
{
    private static int _passed;

    [STAThread]
    private static int Main()
    {
        try
        {
            TestReminderCalculator();
            TestDataStoreAndRecovery();
            TestMainViewModel();
            Console.WriteLine($"PASSED: {_passed} assertions");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAILED: " + ex);
            return 1;
        }
    }

    private static void TestReminderCalculator()
    {
        var day = new DateTime(2027, 1, 10);
        var time = new TimeSpan(10, 30, 0);

        Assert(ReminderCalculator.Compute(day, time, ReminderOption.None) is null, "no reminder computes to null");
        Assert(ReminderCalculator.Compute(day, time, ReminderOption.AtTime) == day.AddHours(10.5), "timed reminder at start");
        Assert(ReminderCalculator.Compute(day, time, ReminderOption.TenMinutesBefore) == day.AddHours(10.5).AddMinutes(-10), "10 minutes before");
        Assert(ReminderCalculator.Compute(day, time, ReminderOption.ThirtyMinutesBefore) == day.AddHours(10.5).AddMinutes(-30), "30 minutes before");
        Assert(ReminderCalculator.Compute(day, time, ReminderOption.OneHourBefore) == day.AddHours(9.5), "1 hour before");
        Assert(ReminderCalculator.Compute(day, time, ReminderOption.OneDayBefore) == day.AddDays(-1).AddHours(10.5), "1 day before for a timed event");
        Assert(ReminderCalculator.Compute(day, null, ReminderOption.AtTime) == day.AddHours(9), "all-day event is reminded at 09:00");
        Assert(ReminderCalculator.Compute(day, null, ReminderOption.OneDayBefore) == day.AddDays(-1).AddHours(9), "all-day previous-day reminder at 09:00");
        Assert(ReminderCalculator.LabelFor(ReminderOption.OneDayBefore, true) == "前一天 09:00", "all-day reminder label");
        Assert(ReminderCalculator.LabelFor(ReminderOption.OneDayBefore, false) == "提前 1 天", "timed reminder label");
        Assert(ReminderCalculator.TimedOptions.Length == 6 && ReminderCalculator.AllDayOptions.Length == 3, "reminder option lists");
    }

    private static void TestDataStoreAndRecovery()
    {
        var temp = Path.Combine(Path.GetTempPath(), "ZhaoxiCalendar.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        var oldOverride = Environment.GetEnvironmentVariable("ZHAOXI_CALENDAR_DATA_DIR");
        Environment.SetEnvironmentVariable("ZHAOXI_CALENDAR_DATA_DIR", temp);
        try
        {
            var store = new DataStore();
            var id = Guid.NewGuid();
            var data = new AppData
            {
                Events =
                {
                    new CalendarEvent
                    {
                        Id = id,
                        Title = "数据持久化测试",
                        Date = new DateTime(2027, 2, 3),
                        Time = new TimeSpan(8, 45, 0),
                        Notes = "中文备注与原样字段",
                        ColorKey = "sage",
                        Reminder = ReminderOption.TenMinutesBefore,
                        ReminderAt = new DateTime(2027, 2, 3, 8, 35, 0)
                    }
                }
            };
            data.Settings.PinOnTop = true;
            data.Settings.Width = 1190;
            store.Save(data);

            Assert(File.Exists(store.DataFile), "data.json created");
            var bytes = File.ReadAllBytes(store.DataFile);
            Assert(!(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF), "data written as UTF-8 without BOM");
            Assert(File.ReadAllText(store.DataFile).Contains("数据持久化测试"), "Chinese text is not lost");
            Assert(!File.Exists(store.DataFile + ".tmp"), "temporary write file is moved into place");

            var reloaded = new DataStore().Load();
            Assert(reloaded.Events.Count == 1 && reloaded.Events[0].Id == id, "event round-trips by id");
            var item = reloaded.Events[0];
            Assert(item.Title == "数据持久化测试" && item.Notes == "中文备注与原样字段", "title and notes round-trip");
            Assert(item.Date == new DateTime(2027, 2, 3) && item.Time == new TimeSpan(8, 45, 0), "local date and time round-trip");
            Assert(item.ColorKey == "sage" && item.Reminder == ReminderOption.TenMinutesBefore, "colour and reminder round-trip");
            Assert(item.ReminderAt == new DateTime(2027, 2, 3, 8, 35, 0), "reminder time round-trips");
            Assert(reloaded.Settings.PinOnTop && Math.Abs(reloaded.Settings.Width.GetValueOrDefault() - 1190) < 0.01, "settings round-trip");

            // A malformed file must be preserved, not overwritten silently.
            var broken = "{ this is not valid json";
            File.WriteAllText(store.DataFile, broken);
            var recoveryStore = new DataStore();
            var recovered = recoveryStore.Load();
            Assert(recovered.Events.Count == 0, "malformed data loads an empty calendar");
            Assert(!string.IsNullOrWhiteSpace(recoveryStore.LoadWarning), "load warning is surfaced");
            var backup = Directory.GetFiles(temp, "data.corrupt-*.json").Single();
            Assert(File.ReadAllText(backup) == broken, "unreadable original is backed up byte-for-byte");
        }
        finally
        {
            Environment.SetEnvironmentVariable("ZHAOXI_CALENDAR_DATA_DIR", oldOverride);
            try
            {
                Directory.Delete(temp, recursive: true);
            }
            catch
            {
                // Temp cleanup must not hide a test result.
            }
        }
    }

    private static void TestMainViewModel()
    {
        var today = DateTime.Today;
        var now = DateTime.Now;
        var allDayToday = new CalendarEvent
        {
            Title = "全天计划",
            Date = today,
            Time = null,
            ColorKey = "plum",
            CreatedAt = now.AddMinutes(-5)
        };
        var completedMorning = new CalendarEvent
        {
            Title = "已完成上午计划",
            Date = today,
            Time = new TimeSpan(9, 0, 0),
            IsCompleted = true,
            Reminder = ReminderOption.AtTime,
            ReminderAt = now.AddMinutes(-2),
            ReminderSent = false,
            CreatedAt = now.AddMinutes(-4)
        };
        var dueEvening = new CalendarEvent
        {
            Title = "即将提醒的计划",
            Date = today,
            Time = new TimeSpan(18, 0, 0),
            Reminder = ReminderOption.ThirtyMinutesBefore,
            ReminderAt = now.AddMinutes(-1),
            ReminderSent = false,
            CreatedAt = now.AddMinutes(-3)
        };
        var tomorrow = new CalendarEvent
        {
            Title = "明天计划",
            Date = today.AddDays(1),
            Time = new TimeSpan(10, 0, 0),
            CreatedAt = now.AddMinutes(-2)
        };
        var completedFuture = new CalendarEvent
        {
            Title = "已完成的未来计划",
            Date = today.AddDays(4),
            Time = new TimeSpan(11, 0, 0),
            IsCompleted = true
        };
        var past = new CalendarEvent
        {
            Title = "过去的计划",
            Date = today.AddDays(-1),
            Time = new TimeSpan(12, 0, 0)
        };

        var events = new List<CalendarEvent> { dueEvening, completedFuture, allDayToday, past, tomorrow, completedMorning };
        var vm = new MainViewModel(events);

        Assert(vm.Days.Count == 42, "calendar builds a stable six-week grid");
        Assert(vm.Days.Count(x => x.IsToday) == 1, "exactly one today cell");
        Assert(vm.Days.Single(x => x.IsToday).IsSelected, "today is selected initially");
        Assert(vm.SelectedEvents.Count == 3, "selected date shows all of its events");
        Assert(vm.SelectedEvents[0].TimeText == "全天", "all-day event sorts first");
        Assert(vm.SelectedEvents[1].TimeText == "09:00" && vm.SelectedEvents[2].TimeText == "18:00", "timed events sort by time");
        Assert(vm.SelectedEvents[1].IsCompleted && vm.SelectedEvents[1].TitleDecorations is not null, "completed event is shown as done");
        Assert(vm.SelectedSummary.Contains("3 项计划") && vm.SelectedSummary.Contains("已完成 1 项"), "daily progress summary is accurate");
        Assert(vm.HasSelectedEvents && !vm.IsSelectedEmpty, "non-empty day hides the empty state");
        Assert(Math.Abs(vm.SelectedProgress - 100.0 / 3) < 0.001, "completion progress is accurate");

        Assert(vm.UpcomingEvents.Count == 3, "future agenda includes today's open items and tomorrow, not completed or past");
        Assert(vm.UpcomingEvents[0].Title == "全天计划" && vm.UpcomingEvents[0].ShowDateHeader, "agenda starts with today's earliest open event");
        Assert(vm.UpcomingEvents[0].DateHeaderText.StartsWith("今天 · "), "today header is labelled");
        Assert(vm.UpcomingEvents[1].Title == "即将提醒的计划" && !vm.UpcomingEvents[1].ShowDateHeader, "same-day events share one date header");
        Assert(vm.UpcomingEvents[2].ShowDateHeader && vm.UpcomingEvents[2].DateHeaderText.StartsWith("明天 · "), "tomorrow gets a new header");
        Assert(vm.AgendaTabTitle == "未来日程 · 3" && !vm.IsAgendaEmpty, "agenda count is displayed");

        var due = vm.CollectDueReminders(now, out var anyChanged);
        Assert(anyChanged && due.Count == 1 && due[0].Title == "即将提醒的计划", "only open due events are notified");
        Assert(completedMorning.ReminderSent && dueEvening.ReminderSent, "completed and open due reminders are each marked sent");
        var dueAgain = vm.CollectDueReminders(now.AddSeconds(1), out var anyChangedAgain);
        Assert(!anyChangedAgain && dueAgain.Count == 0, "a reminder is never fired twice");

        var selectedDay = vm.SelectedDate.Day;
        vm.NavigateMonth(1);
        Assert(vm.DisplayMonth == new DateTime(today.Year, today.Month, 1).AddMonths(1), "next-month navigation moves the display month");
        Assert(vm.SelectedDate.Month == vm.DisplayMonth.Month && vm.SelectedDate.Day == Math.Min(selectedDay, DateTime.DaysInMonth(vm.DisplayMonth.Year, vm.DisplayMonth.Month)), "day-of-month is preserved or clamped");
        vm.GoToday();
        Assert(vm.SelectedDate == today && vm.DisplayMonth.Month == today.Month, "go-today restores today's month and date");

        vm.ShowAgendaMode();
        Assert(vm.IsAgendaMode && !vm.IsDayMode, "agenda mode switches");
        vm.SelectDate(today.AddDays(1));
        Assert(vm.IsDayMode && vm.SelectedDate == today.AddDays(1), "selecting a date returns to the day view");
        Assert(vm.SelectedEvents.Count == 1 && vm.SelectedEvents[0].Title == "明天计划", "selecting a date changes the visible day");

        // Another-year date validates year rollover and date headers.
        var otherYear = new CalendarEvent
        {
            Title = "新年计划",
            Date = new DateTime(today.Year + 1, 1, 2),
            Time = new TimeSpan(7, 30, 0)
        };
        vm.UpsertEvent(otherYear);
        Assert(vm.SelectedDate == otherYear.Date && vm.DisplayMonth.Year == today.Year + 1 && vm.DisplayMonth.Month == 1, "upsert jumps to the event's month");
        Assert(vm.SelectedEvents.Count == 1 && vm.SelectedEvents[0].Title == "新年计划", "upserted event appears on its date");
        Assert(vm.UpcomingEvents.Any(x => x.Title == "新年计划" && x.DateHeaderText.StartsWith((today.Year + 1) + "年")), "other-year agenda header includes the year");
        Assert(vm.ToggleCompleted(otherYear.Id), "completion toggle succeeds");
        Assert(otherYear.IsCompleted && !vm.UpcomingEvents.Any(x => x.Title == "新年计划"), "completed event leaves the open agenda");
        Assert(vm.DeleteEvent(otherYear.Id), "delete succeeds");
        Assert(vm.SelectedEvents.Count == 0 && vm.IsSelectedEmpty, "deleting the last event restores the empty state");
        Assert(vm.FindEvent(otherYear.Id) is null && !vm.DeleteEvent(otherYear.Id), "deleting twice is harmless");

        // Toggle back on an existing completed item.
        vm.SelectDate(today);
        Assert(vm.ToggleCompleted(completedMorning.Id), "toggle an existing item");
        Assert(!completedMorning.IsCompleted && vm.UpcomingEvents.Any(x => x.Title == "已完成上午计划"), "un-completing returns the item to the open agenda");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }

        _passed++;
    }
}
