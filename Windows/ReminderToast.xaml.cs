using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ZhaoxiCalendar.Models;
using ZhaoxiCalendar.ViewModels;

namespace ZhaoxiCalendar.Windows;

public partial class ReminderToast : Window
{
    private readonly DispatcherTimer _autoClose;
    private bool _closing;

    public ReminderToast(CalendarEvent item)
    {
        InitializeComponent();
        var palette = EventPalette.Get(item.ColorKey);
        IconCircle.Background = palette.Soft;
        IconGlyph.Foreground = palette.Text;
        TitleText.Text = item.Title;
        CaptionText.Text = "日程提醒 · " + (item.IsAllDay ? "全天计划" : "即将开始");
        TimeText.Text = BuildWhenText(item);

        var workArea = SystemParameters.WorkArea;
        Left = workArea.Right - Width - 8;
        Top = workArea.Bottom - Height - 8;

        _autoClose = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _autoClose.Tick += (_, _) => Dismiss();
        Loaded += OnLoaded;
        Closed += (_, _) => _autoClose.Stop();
    }

    public event EventHandler? ViewRequested;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease };
        var slide = new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease };
        ToastRoot.BeginAnimation(OpacityProperty, fade);
        SlideTransform.BeginAnimation(TranslateTransform.YProperty, slide);
        _autoClose.Start();
    }

    private static string BuildWhenText(CalendarEvent item)
    {
        var weekday = item.Date.DayOfWeek switch
        {
            DayOfWeek.Monday => "周一",
            DayOfWeek.Tuesday => "周二",
            DayOfWeek.Wednesday => "周三",
            DayOfWeek.Thursday => "周四",
            DayOfWeek.Friday => "周五",
            DayOfWeek.Saturday => "周六",
            _ => "周日"
        };
        var date = $"{item.Date.Month}月{item.Date.Day}日 {weekday}";
        return item.Time.HasValue ? $"{date} · {item.Time.Value:hh\\:mm}" : $"{date} · 全天";
    }

    private void Toast_MouseEnter(object sender, MouseEventArgs e)
    {
        _autoClose.Stop();
    }

    private void Toast_MouseLeave(object sender, MouseEventArgs e)
    {
        if (!_closing)
        {
            _autoClose.Interval = TimeSpan.FromSeconds(5);
            _autoClose.Start();
        }
    }

    private void View_Click(object sender, RoutedEventArgs e)
    {
        ViewRequested?.Invoke(this, EventArgs.Empty);
        Dismiss();
    }

    private void Dismiss_Click(object sender, RoutedEventArgs e) => Dismiss();

    private void Dismiss()
    {
        if (_closing)
        {
            return;
        }

        _closing = true;
        _autoClose.Stop();
        Close();
    }
}
