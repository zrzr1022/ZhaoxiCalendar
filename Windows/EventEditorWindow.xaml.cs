using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ZhaoxiCalendar.Models;
using ZhaoxiCalendar.Services;
using ZhaoxiCalendar.ViewModels;

namespace ZhaoxiCalendar.Windows;

public partial class EventEditorWindow : Window
{
    private readonly CalendarEvent _working;
    private bool _initializing = true;
    private string _selectedColor = "coral";
    private ReminderOption _selectedReminder = ReminderOption.None;

    public EventEditorWindow(CalendarEvent draft, bool isNew)
    {
        InitializeComponent();
        _working = draft.Clone();
        _selectedColor = EventPalette.Get(_working.ColorKey).Key;
        _selectedReminder = _working.Reminder;

        HeaderTitle.Text = isNew ? "新建日程" : "编辑日程";
        HeaderSubtitle.Text = isNew
            ? "给未来的自己，留一个清晰的约定。"
            : "更新这项目程的时间、备注或提醒。";
        Title = isNew ? "新建日程 · 朝夕日历" : "编辑日程 · 朝夕日历";

        HourInput.ItemsSource = Enumerable.Range(0, 24).Select(x => x.ToString("00")).ToList();
        MinuteInput.ItemsSource = Enumerable.Range(0, 60).Select(x => x.ToString("00")).ToList();
        DateInput.SelectedDate = _working.Date.Date;
        HourInput.SelectedIndex = _working.Time?.Hours ?? 9;
        MinuteInput.SelectedIndex = _working.Time?.Minutes ?? 0;
        AllDayToggle.IsChecked = _working.IsAllDay;
        TitleInput.Text = _working.Title;
        NotesInput.Text = _working.Notes;
        NotesCountText.Text = $"{_working.Notes.Length} / 300";

        SelectColor(_selectedColor);
        UpdateTimeInputsEnabled();
        UpdateReminderOptions();
        _initializing = false;

        Loaded += (_, _) => Dispatcher.BeginInvoke(new Action(() =>
        {
            TitleInput.Focus();
            TitleInput.SelectAll();
        }), DispatcherPriority.Input);
    }

    public CalendarEvent? ResultEvent { get; private set; }

    private void SelectColor(string key)
    {
        var normalized = EventPalette.Get(key).Key;
        _selectedColor = normalized;
        ColorNameText.Text = EventPalette.Get(normalized).DisplayName;

        CoralSwatch.IsChecked = normalized == "coral";
        SageSwatch.IsChecked = normalized == "sage";
        AmberSwatch.IsChecked = normalized == "amber";
        BlueSwatch.IsChecked = normalized == "blue";
        PlumSwatch.IsChecked = normalized == "plum";
    }

    private void ColorRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: string key })
        {
            _selectedColor = EventPalette.Get(key).Key;
            if (ColorNameText is not null)
            {
                ColorNameText.Text = EventPalette.Get(_selectedColor).DisplayName;
            }
        }
    }

    private bool IsAllDay => AllDayToggle.IsChecked == true;

    private void UpdateTimeInputsEnabled()
    {
        var enabled = !IsAllDay;
        HourInput.IsEnabled = enabled;
        MinuteInput.IsEnabled = enabled;
    }

    private (ReminderOption Value, string Label)[] CurrentReminderOptions()
        => IsAllDay ? ReminderCalculator.AllDayOptions : ReminderCalculator.TimedOptions;

    private void UpdateReminderOptions()
    {
        var options = CurrentReminderOptions();
        var index = Array.FindIndex(options, x => x.Value == _selectedReminder);
        if (index < 0)
        {
            _selectedReminder = _selectedReminder == ReminderOption.None ? ReminderOption.None : ReminderOption.AtTime;
            index = Array.FindIndex(options, x => x.Value == _selectedReminder);
        }

        _initializing = true;
        ReminderInput.ItemsSource = options.Select(x => x.Label).ToList();
        ReminderInput.SelectedIndex = Math.Max(0, index);
        _initializing = false;
    }

    private void AllDayToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        UpdateTimeInputsEnabled();
        UpdateReminderOptions();
    }

    private void ReminderInput_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || ReminderInput.SelectedIndex < 0)
        {
            return;
        }

        var options = CurrentReminderOptions();
        if (ReminderInput.SelectedIndex < options.Length)
        {
            _selectedReminder = options[ReminderInput.SelectedIndex].Value;
        }
    }

    private void TimeInput_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Intentionally empty: the selections are read when saving.
    }

    private void TitleInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_initializing && TitleError is not null && !string.IsNullOrWhiteSpace(TitleInput.Text))
        {
            TitleError.Visibility = Visibility.Collapsed;
        }
    }

    private void NotesInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (NotesCountText is not null && NotesInput is not null)
        {
            NotesCountText.Text = $"{NotesInput.Text.Length} / 300";
        }
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
        {
            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
                // Mouse released during the call.
            }
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            DialogResult = false;
        }
        else if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            SaveAndClose();
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        SaveAndClose();
    }

    private void SaveAndClose()
    {
        var title = TitleInput.Text.Trim();
        if (title.Length == 0)
        {
            TitleError.Visibility = Visibility.Visible;
            TitleInput.Focus();
            return;
        }

        var date = (DateInput.SelectedDate ?? DateTime.Today).Date;
        var hour = Math.Max(0, HourInput.SelectedIndex);
        var minute = Math.Max(0, MinuteInput.SelectedIndex);
        TimeSpan? time = IsAllDay ? null : new TimeSpan(hour, minute, 0);
        var reminder = _selectedReminder;
        var reminderAt = ReminderCalculator.Compute(date, time, reminder);

        ResultEvent = new CalendarEvent
        {
            Id = _working.Id,
            Title = title,
            Date = date,
            Time = time,
            Notes = NotesInput.Text.Trim(),
            ColorKey = _selectedColor,
            IsCompleted = _working.IsCompleted,
            Reminder = reminder,
            ReminderAt = reminderAt,
            ReminderSent = _working.ReminderSent,
            CreatedAt = _working.CreatedAt,
            UpdatedAt = DateTime.Now
        };

        DialogResult = true;
    }
}
