using System;
using ZhaoxiCalendar.Models;

namespace ZhaoxiCalendar.Services;

public static class ReminderCalculator
{
    public static readonly (ReminderOption Value, string Label)[] TimedOptions =
    {
        (ReminderOption.None, "不提醒"),
        (ReminderOption.AtTime, "准时提醒"),
        (ReminderOption.TenMinutesBefore, "提前 10 分钟"),
        (ReminderOption.ThirtyMinutesBefore, "提前 30 分钟"),
        (ReminderOption.OneHourBefore, "提前 1 小时"),
        (ReminderOption.OneDayBefore, "提前 1 天")
    };

    public static readonly (ReminderOption Value, string Label)[] AllDayOptions =
    {
        (ReminderOption.None, "不提醒"),
        (ReminderOption.AtTime, "当天 09:00"),
        (ReminderOption.OneDayBefore, "前一天 09:00")
    };

    public static DateTime? Compute(DateTime date, TimeSpan? time, ReminderOption option)
    {
        if (option == ReminderOption.None)
        {
            return null;
        }

        var day = date.Date;
        var baseTime = time.HasValue ? day + time.Value : day.AddHours(9);

        return option switch
        {
            ReminderOption.AtTime => baseTime,
            ReminderOption.TenMinutesBefore => baseTime.AddMinutes(-10),
            ReminderOption.ThirtyMinutesBefore => baseTime.AddMinutes(-30),
            ReminderOption.OneHourBefore => baseTime.AddHours(-1),
            ReminderOption.OneDayBefore => baseTime.AddDays(-1),
            _ => null
        };
    }

    public static string LabelFor(ReminderOption option, bool allDay)
    {
        foreach (var item in allDay ? AllDayOptions : TimedOptions)
        {
            if (item.Value == option)
            {
                return item.Label;
            }
        }

        return "不提醒";
    }
}
