using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using ZhaoxiCalendar.Services;

namespace ZhaoxiCalendar;

public partial class App : Application
{
    private const string MutexName = @"Local\ZhaoxiCalendar.SingleInstance";
    private const string ActivateEventName = @"Local\ZhaoxiCalendar.Activate";

    private Mutex? _mutex;
    private bool _ownsMutex;
    private EventWaitHandle? _activateEvent;
    private RegisteredWaitHandle? _activationWait;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        _mutex = new Mutex(false, MutexName);
        try
        {
            _ownsMutex = _mutex.WaitOne(0, false);
        }
        catch (AbandonedMutexException)
        {
            _ownsMutex = true;
        }

        if (!_ownsMutex)
        {
            SignalExistingInstance();
            Shutdown();
            return;
        }

        _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        _activationWait = ThreadPool.RegisterWaitForSingleObject(
            _activateEvent,
            (_, _) =>
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (MainWindow is MainWindow window)
                    {
                        window.ShowFromExternal();
                    }
                }));
            },
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);

        try
        {
            var store = new DataStore();
            var window = new MainWindow(store, e.Args);
            MainWindow = window;
            if (!window.StartMinimized)
            {
                window.Show();
            }
        }
        catch (Exception ex)
        {
            LogError(ex);
            MessageBox.Show(
                "朝夕日历启动失败：\n" + ex.Message + "\n\n错误详情已写入本机日志。",
                "朝夕日历",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private static void SignalExistingInstance()
    {
        try
        {
            using var activate = EventWaitHandle.OpenExisting(ActivateEventName);
            activate.Set();
        }
        catch
        {
            MessageBox.Show(
                "朝夕日历已经在运行了，请查看任务栏或系统托盘。",
                "朝夕日历",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogError(e.Exception);
        MessageBox.Show(
            "朝夕日历遇到一个意外错误：\n" + e.Exception.Message + "\n\n错误详情已写入本机日志。",
            "朝夕日历",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
        if (MainWindow is MainWindow window)
        {
            window.ForceExitForShutdown();
        }
        else
        {
            Shutdown(1);
        }
    }

    private static void LogError(Exception exception)
    {
        try
        {
            var overrideDirectory = Environment.GetEnvironmentVariable("ZHAOXI_CALENDAR_DATA_DIR");
            var directory = string.IsNullOrWhiteSpace(overrideDirectory)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZhaoxiCalendar")
                : Path.GetFullPath(overrideDirectory);
            Directory.CreateDirectory(directory);
            var logFile = Path.Combine(directory, "error.log");
            File.AppendAllText(
                logFile,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {exception}{Environment.NewLine}{Environment.NewLine}",
                Encoding.UTF8);
        }
        catch
        {
            // Logging must never mask the original error.
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            _activationWait?.Unregister(null);
            _activateEvent?.Dispose();
        }
        catch
        {
            // Nothing else to release.
        }

        if (_ownsMutex)
        {
            try
            {
                _mutex?.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // The mutex can already be released during an abnormal shutdown.
            }
        }

        _mutex?.Dispose();
        base.OnExit(e);
    }
}
