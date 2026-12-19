using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using ZhaoxiCalendar.Models;
using ZhaoxiCalendar.Services;
using ZhaoxiCalendar.ViewModels;
using ZhaoxiCalendar.Windows;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace ZhaoxiCalendar;

public partial class MainWindow : Window
{
    private readonly DataStore _store;
    private readonly AppData _data;
    private readonly AppSettings _settings;
    private readonly MainViewModel _viewModel;
    private readonly DispatcherTimer _reminderTimer;
    private readonly DispatcherTimer _settingsSaveTimer;
    private readonly Queue<CalendarEvent> _toastQueue = new();
    private readonly string? _loadWarning;
    private ReminderToast? _activeToast;
    private WinForms.NotifyIcon? _trayIcon;
    private WinForms.ToolStripMenuItem? _trayPinItem;
    private WinForms.ToolStripMenuItem? _trayStartupItem;
    private bool _isExiting;
    private bool _isLoaded;
    private bool _hasShownTrayHint;
    private bool _isSettingsOpen;
    private bool _loadWarningShown;

    [DllImport("user32.dll")]
    private static extern bool MessageBeep(uint type);

    public MainWindow(DataStore store, string[] args)
    {
        InitializeComponent();

        _store = store;
        StartMinimized = args.Any(a => string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase));
        _data = _store.Load();
        _settings = _data.Settings;
        _loadWarning = _store.LoadWarning;
        _viewModel = new MainViewModel(_data.Events);

        DataContext = _viewModel;
        ApplySavedWindowBounds();
        ApplyPinnedState(_settings.PinOnTop);

        _reminderTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _reminderTimer.Tick += ReminderTimer_Tick;
        _settingsSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(750) };
        _settingsSaveTimer.Tick += (_, _) =>
        {
            _settingsSaveTimer.Stop();
            SaveData(updateStatus: false);
        };

        Loaded += MainWindow_Loaded;
        if (Application.Current is not null)
        {
            Application.Current.SessionEnding += (_, _) => _isExiting = true;
        }

        // Refresh the executable path in the Windows startup entry if the app was moved.
        if (_settings.StartWithWindows && !StartupManager.SetEnabled(true, out _))
        {
            _settings.StartWithWindows = false;
            SaveData(updateStatus: false);
        }

        InitializeTray();
        SyncTrayMenu();
        _reminderTimer.Start();
    }

    public bool StartMinimized { get; }

    public void ShowFromExternal()
    {
        ShowMainWindow();
    }

    public void ForceExitForShutdown()
    {
        _isExiting = true;
        Close();
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        if (_isLoaded)
        {
            return;
        }

        _isLoaded = true;
        UpdateBoundsToSettings();
        CheckDayRolloverAndReminders();

        if (!string.IsNullOrEmpty(_loadWarning) && !_loadWarningShown)
        {
            _loadWarningShown = true;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                MessageBox.Show(this, _loadWarning, "朝夕日历", MessageBoxButton.OK, MessageBoxImage.Warning);
            }), DispatcherPriority.ApplicationIdle);
        }
    }

    private void ApplySavedWindowBounds()
    {
        var workArea = SystemParameters.WorkArea;
        var maxWidth = Math.Max(MinWidth, workArea.Width - 12);
        var maxHeight = Math.Max(MinHeight, workArea.Height - 12);
        var width = Math.Clamp(_settings.Width ?? Width, MinWidth, maxWidth);
        var height = Math.Clamp(_settings.Height ?? Height, MinHeight, maxHeight);
        Width = width;
        Height = height;

        var hasSavedPosition = _settings.Left.HasValue && _settings.Top.HasValue;
        if (hasSavedPosition)
        {
            var left = _settings.Left!.Value;
            var top = _settings.Top!.Value;
            var stillVisible = left + width - 160 >= workArea.Left &&
                               left + 160 <= workArea.Right &&
                               top + height - 100 >= workArea.Top &&
                               top + 80 <= workArea.Bottom;
            if (stillVisible)
            {
                Left = Math.Clamp(left, workArea.Left - width + 160, workArea.Right - 160);
                Top = Math.Clamp(top, workArea.Top, workArea.Bottom - 80);
                return;
            }
        }

        Left = workArea.Left + (workArea.Width - width) / 2;
        Top = workArea.Top + Math.Max(0, (workArea.Height - height) / 2 - 6);
    }

    private void UpdateBoundsToSettings()
    {
        // While minimized Windows reports the window at -32000. Never persist that position.
        if (!_isLoaded || !IsVisible || WindowState != WindowState.Normal ||
            double.IsNaN(Left) || double.IsNaN(Top) ||
            double.IsInfinity(Left) || double.IsInfinity(Top) ||
            Left < -10000 || Top < -10000)
        {
            return;
        }

        _settings.Left = Left;
        _settings.Top = Top;
        _settings.Width = Width;
        _settings.Height = Height;
    }

    private void ScheduleSettingsSave()
    {
        _settingsSaveTimer.Stop();
        _settingsSaveTimer.Start();
    }

    private void Window_LocationChanged(object? sender, EventArgs e)
    {
        if (_isLoaded)
        {
            UpdateBoundsToSettings();
            ScheduleSettingsSave();
        }
    }

    private void Window_SizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (_isLoaded)
        {
            UpdateBoundsToSettings();
            ScheduleSettingsSave();
        }
    }

    private bool SaveData(bool updateStatus = true)
    {
        try
        {
            _store.Save(_data);
            if (updateStatus)
            {
                _viewModel.MarkSaved(DateTime.Now);
            }

            return true;
        }
        catch (Exception ex)
        {
            var owner = IsVisible ? this : null;
            var message = "保存日程时遇到问题：\n" + ex.Message + "\n\n请检查磁盘空间，或设置中的数据文件夹是否可写。";
            if (owner is not null)
            {
                MessageBox.Show(owner, message, "朝夕日历", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            else
            {
                MessageBox.Show(message, "朝夕日历", MessageBoxButton.OK, MessageBoxImage.Error);
            }

            return false;
        }
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || e.ButtonState != MouseButtonState.Pressed)
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            return;
        }

        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // The mouse can be released between the event and the drag call.
        }

        UpdateBoundsToSettings();
        ScheduleSettingsSave();
    }

    private void PrevMonth_Click(object sender, RoutedEventArgs e) => _viewModel.NavigateMonth(-1);

    private void NextMonth_Click(object sender, RoutedEventArgs e) => _viewModel.NavigateMonth(1);

    private void Today_Click(object sender, RoutedEventArgs e) => _viewModel.GoToday();

    private void DayButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: DayCellViewModel cell })
        {
            _viewModel.SelectDate(cell.Date);
        }
    }

    private void DayButton_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || sender is not FrameworkElement { DataContext: DayCellViewModel cell })
        {
            return;
        }

        e.Handled = true;
        _viewModel.SelectDate(cell.Date);
        OpenAddEvent(cell.Date);
    }

    private void DayTab_Checked(object sender, RoutedEventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        _viewModel.ShowDayMode();
    }

    private void AgendaTab_Checked(object sender, RoutedEventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        _viewModel.ShowAgendaMode();
    }

    private void AddSelected_Click(object sender, RoutedEventArgs e)
    {
        OpenAddEvent(_viewModel.SelectedDate);
    }

    private void AddFromAgenda_Click(object sender, RoutedEventArgs e)
    {
        var date = _viewModel.SelectedDate.Date >= DateTime.Today ? _viewModel.SelectedDate : DateTime.Today;
        OpenAddEvent(date);
    }

    private void EventCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.CheckBox toggle &&
            toggle.DataContext is EventItemViewModel item)
        {
            // Binding updates and programmatic refreshes are not user toggles.
            if (item.IsCompleted == (toggle.IsChecked == true))
            {
                return;
            }

            _viewModel.ToggleCompleted(item.Id);
            SaveData();
        }
    }

    private void EditEvent_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: EventItemViewModel item })
        {
            OpenEditEvent(item.Id);
        }
    }

    private void DeleteEvent_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: EventItemViewModel item })
        {
            return;
        }

        var title = item.Title.Length > 22 ? item.Title[..22] + "…" : item.Title;
        var confirm = new ConfirmWindow(
            "删除这项目程？",
            $"「{title}」将从日历中移除，删除后无法恢复。",
            "删除日程",
            isDanger: true)
        {
            Owner = this
        };

        if (confirm.ShowDialog() == true)
        {
            _viewModel.DeleteEvent(item.Id);
            SaveData();
        }
    }

    private void OpenAddEvent(DateTime date)
    {
        var draft = new CalendarEvent
        {
            Id = Guid.NewGuid(),
            Date = date.Date,
            Time = SuggestDefaultTime(date.Date),
            ColorKey = "coral",
            Reminder = ReminderOption.None,
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };

        var editor = new EventEditorWindow(draft, isNew: true) { Owner = this };
        if (editor.ShowDialog() == true && editor.ResultEvent is not null)
        {
            PersistEditedEvent(editor.ResultEvent);
        }
    }

    private void OpenEditEvent(Guid id)
    {
        var existing = _viewModel.FindEvent(id);
        if (existing is null)
        {
            return;
        }

        var editor = new EventEditorWindow(existing.Clone(), isNew: false) { Owner = this };
        if (editor.ShowDialog() == true && editor.ResultEvent is not null)
        {
            PersistEditedEvent(editor.ResultEvent);
        }
    }

    private void PersistEditedEvent(CalendarEvent incoming)
    {
        var existing = _viewModel.FindEvent(incoming.Id);
        incoming.Title = incoming.Title.Trim();
        incoming.Notes = incoming.Notes.Trim();
        incoming.Date = incoming.Date.Date;

        if (existing is not null)
        {
            incoming.CreatedAt = existing.CreatedAt;
            if (incoming.ReminderAt.HasValue && existing.ReminderAt == incoming.ReminderAt)
            {
                incoming.ReminderSent = existing.ReminderSent;
            }
            else
            {
                incoming.ReminderSent = incoming.ReminderAt.HasValue &&
                                        incoming.ReminderAt.Value <= DateTime.Now.AddSeconds(-5);
            }
        }
        else
        {
            incoming.ReminderSent = incoming.ReminderAt.HasValue &&
                                    incoming.ReminderAt.Value <= DateTime.Now.AddSeconds(-5);
        }

        if (incoming.Reminder == ReminderOption.None || !incoming.ReminderAt.HasValue)
        {
            incoming.ReminderSent = false;
        }

        incoming.UpdatedAt = DateTime.Now;
        _viewModel.UpsertEvent(incoming);
        SaveData();
        CheckReminders();
    }

    private static TimeSpan? SuggestDefaultTime(DateTime date)
    {
        var now = DateTime.Now;
        if (date.Date != now.Date)
        {
            return new TimeSpan(9, 0, 0);
        }

        if (now.Hour >= 22)
        {
            return null;
        }

        var next = now.AddMinutes(30);
        var extra = (15 - next.Minute % 15) % 15;
        next = next.AddMinutes(extra);
        if (next.Date != now.Date)
        {
            return null;
        }

        return new TimeSpan(next.Hour, next.Minute, 0);
    }

    private void PinButton_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isLoaded)
        {
            return;
        }

        SetPinned(PinButton.IsChecked == true, persist: true);
    }

    private void ApplyPinnedState(bool pinned)
    {
        _settings.PinOnTop = pinned;
        Topmost = pinned;
        PinButton.IsChecked = pinned;
    }

    private void SetPinned(bool pinned, bool persist)
    {
        ApplyPinnedState(pinned);
        SyncTrayMenu();
        if (persist && _isLoaded)
        {
            SaveData(updateStatus: false);
        }
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        OpenSettings();
    }

    private void OpenSettings()
    {
        if (_isSettingsOpen)
        {
            return;
        }

        _isSettingsOpen = true;
        try
        {
            var dialog = new SettingsWindow(_settings, _store.DataDirectory) { Owner = this };
            dialog.SettingsChanged += (_, _) =>
            {
                ApplyPinnedState(_settings.PinOnTop);
                SyncTrayMenu();
                ScheduleSettingsSave();
            };
            dialog.ShowDialog();
        }
        finally
        {
            _isSettingsOpen = false;
        }
    }

    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!_isExiting && _settings.CloseToTray)
        {
            e.Cancel = true;
            _settingsSaveTimer.Stop();
            UpdateBoundsToSettings();
            SaveData(updateStatus: false);
            Hide();

            if (!_hasShownTrayHint)
            {
                _hasShownTrayHint = true;
                try
                {
                    _trayIcon?.ShowBalloonTip(
                        2600,
                        "朝夕日历还在运行",
                        "到点的日程仍会提醒你。单击托盘图标即可重新打开。",
                        WinForms.ToolTipIcon.None);
                }
                catch
                {
                    // A balloon tip is only a convenience.
                }
            }

            return;
        }

        _settingsSaveTimer.Stop();
        UpdateBoundsToSettings();
        SaveData(updateStatus: false);
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        _isExiting = true;
        _reminderTimer.Stop();
        _settingsSaveTimer.Stop();
        try
        {
            _activeToast?.Close();
        }
        catch
        {
            // Window may already be closing.
        }

        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }

        Application.Current?.Shutdown();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (e.Key == Key.N)
            {
                e.Handled = true;
                OpenAddEvent(_viewModel.SelectedDate);
            }
            else if (e.Key == Key.T)
            {
                e.Handled = true;
                _viewModel.GoToday();
            }
            else if (e.Key == Key.Left)
            {
                e.Handled = true;
                _viewModel.NavigateMonth(-1);
            }
            else if (e.Key == Key.Right)
            {
                e.Handled = true;
                _viewModel.NavigateMonth(1);
            }
        }
        else if (e.Key == Key.Escape && _viewModel.IsAgendaMode)
        {
            _viewModel.ShowDayMode();
        }
    }

    // --- Reminders -----------------------------------------------------------

    private void ReminderTimer_Tick(object? sender, EventArgs e)
    {
        CheckDayRolloverAndReminders();
    }

    private void CheckDayRolloverAndReminders()
    {
        _viewModel.CheckDayRollover();
        CheckReminders();
    }

    private void CheckReminders()
    {
        var now = DateTime.Now;
        var due = _viewModel.CollectDueReminders(now, out var anyChanged);
        if (anyChanged)
        {
            SaveData(updateStatus: false);
        }

        if (due.Count == 0)
        {
            return;
        }

        foreach (var item in due)
        {
            _toastQueue.Enqueue(item);
        }

        if (_activeToast is null)
        {
            ShowNextToast();
        }
    }

    private void ShowNextToast()
    {
        if (_isExiting || _toastQueue.Count == 0)
        {
            _activeToast = null;
            return;
        }

        var item = _toastQueue.Dequeue();
        var toast = new ReminderToast(item);
        _activeToast = toast;
        toast.ViewRequested += (_, _) =>
        {
            var current = _viewModel.FindEvent(item.Id);
            if (current is not null)
            {
                _viewModel.SelectDate(current.Date);
                ShowMainWindow();
            }
        };
        toast.Closed += (_, _) =>
        {
            _activeToast = null;
            if (!_isExiting)
            {
                Dispatcher.BeginInvoke(new Action(ShowNextToast), DispatcherPriority.Background);
            }
        };

        if (_settings.ReminderSound)
        {
            try
            {
                MessageBeep(0x00000040);
            }
            catch
            {
                // Sound is optional.
            }
        }

        toast.Show();
    }

    // --- System tray ---------------------------------------------------------

    private void InitializeTray()
    {
        var menu = new WinForms.ContextMenuStrip
        {
            Font = new Drawing.Font("Microsoft YaHei UI", 9F),
            ShowImageMargin = false
        };

        var openItem = new WinForms.ToolStripMenuItem("打开朝夕日历");
        openItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(ShowMainWindow));
        menu.Items.Add(openItem);

        var newItem = new WinForms.ToolStripMenuItem("新建日程");
        newItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(() =>
        {
            ShowMainWindow();
            OpenAddEvent(DateTime.Today);
        }));
        menu.Items.Add(newItem);
        menu.Items.Add(new WinForms.ToolStripSeparator());

        _trayPinItem = new WinForms.ToolStripMenuItem("始终置顶");
        _trayPinItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(() => SetPinned(!_settings.PinOnTop, persist: true)));
        menu.Items.Add(_trayPinItem);

        _trayStartupItem = new WinForms.ToolStripMenuItem("开机自动启动");
        _trayStartupItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(ToggleStartupFromTray));
        menu.Items.Add(_trayStartupItem);
        menu.Items.Add(new WinForms.ToolStripSeparator());

        var exitItem = new WinForms.ToolStripMenuItem("退出朝夕日历");
        exitItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(ExitApplication));
        menu.Items.Add(exitItem);
        menu.Opening += (_, _) => SyncTrayMenu();

        var icon = LoadTrayIcon();
        _trayIcon = new WinForms.NotifyIcon
        {
            Icon = icon,
            Text = "朝夕日历 · 记录每一天的计划",
            ContextMenuStrip = menu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => Dispatcher.BeginInvoke(new Action(ShowMainWindow));
        _trayIcon.BalloonTipClicked += (_, _) => Dispatcher.BeginInvoke(new Action(ShowMainWindow));
    }

    private static Drawing.Icon LoadTrayIcon()
    {
        try
        {
            var path = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(path))
            {
                var icon = Drawing.Icon.ExtractAssociatedIcon(path);
                if (icon is not null)
                {
                    return icon;
                }
            }
        }
        catch
        {
            // Fall through to the stock icon.
        }

        return Drawing.SystemIcons.Application;
    }

    private void SyncTrayMenu()
    {
        if (_trayPinItem is not null)
        {
            _trayPinItem.Checked = _settings.PinOnTop;
        }

        if (_trayStartupItem is not null)
        {
            _trayStartupItem.Checked = _settings.StartWithWindows;
        }
    }

    private void ToggleStartupFromTray()
    {
        var target = !_settings.StartWithWindows;
        if (StartupManager.SetEnabled(target, out var error))
        {
            _settings.StartWithWindows = target;
            SyncTrayMenu();
            SaveData(updateStatus: false);
        }
        else
        {
            MessageBox.Show(this, "无法修改开机启动设置：\n" + error, "朝夕日历", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ShowMainWindow()
    {
        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        if (!Topmost)
        {
            // A short topmost pulse makes Activate reliable when the window was hidden.
            Topmost = true;
            Topmost = false;
        }

        Activate();
        Focus();
    }

    private void ExitApplication()
    {
        _isExiting = true;
        _settingsSaveTimer.Stop();
        UpdateBoundsToSettings();
        SaveData(updateStatus: false);
        Close();
    }
}
