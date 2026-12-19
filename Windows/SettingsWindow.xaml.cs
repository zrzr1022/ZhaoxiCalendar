using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using ZhaoxiCalendar.Models;
using ZhaoxiCalendar.Services;

namespace ZhaoxiCalendar.Windows;

public partial class SettingsWindow : Window
{
    private readonly AppSettings _settings;
    private readonly string _dataDirectory;
    private bool _loading = true;

    public SettingsWindow(AppSettings settings, string dataDirectory)
    {
        InitializeComponent();
        _settings = settings;
        _dataDirectory = dataDirectory;

        PinToggle.IsChecked = settings.PinOnTop;
        TrayToggle.IsChecked = settings.CloseToTray;
        SoundToggle.IsChecked = settings.ReminderSound;
        StartupToggle.IsChecked = settings.StartWithWindows;
        DataPathText.Text = Path.Combine(dataDirectory, "data.json");
        _loading = false;
    }

    public event EventHandler? SettingsChanged;

    private void Toggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading || sender is not System.Windows.Controls.CheckBox toggle)
        {
            return;
        }

        var value = toggle.IsChecked == true;
        if (ReferenceEquals(toggle, StartupToggle))
        {
            if (!StartupManager.SetEnabled(value, out var error))
            {
                _loading = true;
                toggle.IsChecked = !value;
                _loading = false;
                MessageBox.Show(
                    this,
                    "无法修改开机启动设置：\n" + error,
                    "朝夕日历",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            _settings.StartWithWindows = value;
        }
        else if (ReferenceEquals(toggle, PinToggle))
        {
            _settings.PinOnTop = value;
        }
        else if (ReferenceEquals(toggle, TrayToggle))
        {
            _settings.CloseToTray = value;
        }
        else if (ReferenceEquals(toggle, SoundToggle))
        {
            _settings.ReminderSound = value;
        }

        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(_dataDirectory);
            Process.Start(new ProcessStartInfo
            {
                FileName = _dataDirectory,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                "无法打开数据文件夹：\n" + ex.Message,
                "朝夕日历",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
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
            Close();
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
