using System.IO;
using System.Windows;
using System.Windows.Resources;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using SigXorVoice.Infrastructure;
using SigXorVoice.Models;
using SigXorVoice.Services;
using SigXorVoice.Views;
using SigXorVoice.Voice;

namespace SigXorVoice;

/// <summary>
/// 应用入口：托盘、全局热键与语音服务都在这里装配。
/// 关闭主窗口默认只是隐藏（进托盘），只有显式退出或设置关闭「关闭时最小化到托盘」才真正退出。
/// </summary>
public partial class App : Application
{
    private TrayIconHost? _tray;
    private SettingsService? _settings;
    private VoiceInputService? _voice;
    private MainWindow? _mainWindow;
    private bool _exiting;
    private bool _trayHintShown;
    private UpdateInfo? _pendingUpdate;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            CrashLog.Write(args.Exception, "Dispatcher");
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            CrashLog.Write(args.ExceptionObject as Exception, "AppDomain");
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            CrashLog.Write(args.Exception, "Task");
            args.SetObserved();
        };

        if (!SingleInstance.TryStartAsPrimary())
        {
            Shutdown();
            return;
        }

        AppPaths.EnsureCreated();
        _settings = new SettingsService();
        SettingsService.Normalize(_settings.Current);

        if (_settings.Current.AutoStartWithWindows)
        {
            try { AutostartHelper.Set(true); } catch { /* 注册表不可写时忽略 */ }
        }

        var screens = new WpfScreenService();
        _voice = new VoiceInputService(_settings, screens, Dispatcher);
        _voice.NotificationRequested += (title, message) =>
            ShowBalloon(title, message, Forms.ToolTipIcon.Info);
        _voice.ErrorNotificationRequested += (title, message) =>
            ShowBalloon(title, message, Forms.ToolTipIcon.Warning);
        _voice.InstallHotkeys();

        _tray = new TrayIconHost("SigXorVoice", LoadTrayIcon());
        _tray.MainWindowRequested += () => Dispatcher.InvokeAsync(ShowMainWindow);
        _tray.CheckUpdateRequested += () => Dispatcher.InvokeAsync(OnCheckUpdateRequested);
        _tray.StartServiceRequested += () => Dispatcher.InvokeAsync(() => _ = _voice?.StartServiceAsync());
        _tray.StopServiceRequested += () => Dispatcher.InvokeAsync(() => _voice?.StopService());
        _tray.ExitRequested += () => Dispatcher.InvokeAsync(ExitApp);

        SingleInstance.StartActivateListener(Dispatcher, ShowMainWindow);

        bool silent = e.Args.Any(a =>
            string.Equals(a, AutostartHelper.SilentArgument, StringComparison.OrdinalIgnoreCase));
        if (!silent)
            ShowMainWindow();

        HandleStartupHooks();
        _ = _voice.TryAutoStartAsync();
        ScheduleUpdateCheck();
    }

    /// <summary>更新器重启后：写就绪标记（供看门狗判定更新成功）并提示用户已更新 / 已回滚。</summary>
    private void HandleStartupHooks()
    {
        AppSettings settings = _settings!.Current;

        if (!string.IsNullOrEmpty(StartupHooks.UpdatedTo))
        {
            WriteUpdateReadyMarker();
            if (settings.ShowNotifications)
                ShowBalloon("更新完成", $"SigXorVoice 已更新到 v{StartupHooks.UpdatedTo}");
            return;
        }

        if (!string.IsNullOrEmpty(StartupHooks.RolledBackTo))
        {
            if (settings.ShowNotifications)
                ShowBalloon("已回滚到上一版本", $"新版本 v{StartupHooks.RolledBackFrom} 启动失败，已自动回滚到 v{StartupHooks.RolledBackTo}");
            return;
        }

        if (StartupHooks.ManualRollback && settings.ShowNotifications)
            ShowBalloon("已回滚", $"已回滚到上一版本（当前 v{VersionInfo.Version}）");
    }

    private static void WriteUpdateReadyMarker()
    {
        try
        {
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, UpdateService.UpdateReadyMarkerName), "");
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex, "UpdateReadyMarker");
        }
    }

    /// <summary>启动后静默检查更新：只提示有新版本，不直接下载；可在设置中关闭。</summary>
    private async void ScheduleUpdateCheck()
    {
        if (_settings?.Current.AutoCheckUpdates != true)
            return;

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(5));
            if (_exiting)
                return;

            UpdateInfo? info = await new UpdateService().CheckForUpdatesAsync();
            if (info is null || _exiting)
                return;

            _pendingUpdate = info;
            if (_settings.Current.ShowNotifications)
                ShowBalloon("发现新版本", $"SigXorVoice v{info.Version} 已发布，打开主界面「关于」页即可更新。");
            _mainWindow?.ShowPendingUpdate(info);
        }
        catch
        {
            // 启动自动检查失败时静默，不打扰用户
        }
    }

    private void OnCheckUpdateRequested()
    {
        ShowMainWindow();
        _mainWindow?.CheckForUpdatesFromMenu();
    }

    public void ShowMainWindow()
    {
        if (_exiting) return;

        if (_mainWindow is null)
        {
            _mainWindow = new MainWindow(_settings!, _voice!);
            _mainWindow.CloseRequested += OnMainWindowCloseRequested;
            _mainWindow.ExitRequested += ExitApp;
            if (_pendingUpdate is not null)
                _mainWindow.ShowPendingUpdate(_pendingUpdate);
        }

        try
        {
            if (!_mainWindow.IsVisible)
                _mainWindow.Show();
            if (_mainWindow.WindowState == WindowState.Minimized)
                _mainWindow.WindowState = WindowState.Normal;
            WindowPlacement.ForceForeground(_mainWindow);
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex, "ShowMainWindow");
        }
    }

    private void OnMainWindowCloseRequested()
    {
        if (_exiting || _mainWindow is null) return;

        if (_settings?.Current.MinimizeToTray == true)
        {
            _mainWindow.Hide();
            if (!_trayHintShown)
            {
                _trayHintShown = true;
                string shortcut = ShortcutDefinition.FormatVoiceShortcut(_settings.Current.Voice.Shortcut);
                ShowBalloon("SigXorVoice 仍在后台运行", $"按 {shortcut} 即可语音输入，单击托盘图标可重新打开主界面。");
            }
            return;
        }

        ExitApp();
    }

    private void ShowBalloon(string title, string message, Forms.ToolTipIcon icon = Forms.ToolTipIcon.Info)
    {
        if (Dispatcher.CheckAccess())
            _tray?.ShowBalloon(title, message, icon);
        else
            Dispatcher.BeginInvoke(new Action(() => _tray?.ShowBalloon(title, message, icon)));
    }

    /// <summary>供更新服务在启动更新器后请求主进程干净退出（内部会 Environment.Exit）。</summary>
    public static void RequestExit()
    {
        if (Current is App app)
            app.ExitApp();
    }

    private void ExitApp()
    {
        if (_exiting) return;
        _exiting = true;

        try { _voice?.Dispose(); } catch (Exception ex) { CrashLog.Write(ex, "ExitApp.Voice"); }
        try { _tray?.Dispose(); } catch (Exception ex) { CrashLog.Write(ex, "ExitApp.Tray"); }
        SingleInstance.Dispose();

        if (_mainWindow is not null)
        {
            _mainWindow.AllowClose = true;
            try { _mainWindow.Close(); } catch { }
        }

        try { Shutdown(); } catch { }
        // 个别 COM / 音频设备释放会让 WPF 清理滞留；用户要求退出时进程必须真正退出。
        Environment.Exit(0);
    }

    private static System.Drawing.Icon? LoadTrayIcon()
    {
        // 优先按托盘小图标尺寸（16px）读取内嵌 ico，避免系统把 32px 帧缩放发糊。
        try
        {
            StreamResourceInfo? resource = GetResourceStream(new Uri("pack://application:,,,/Resources/icon.ico"));
            if (resource is not null)
            {
                using Stream stream = resource.Stream;
                return new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
            }
        }
        catch
        {
            // 读取资源失败时回退到 exe 图标
        }

        try
        {
            string? exe = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
                return System.Drawing.Icon.ExtractAssociatedIcon(exe);
        }
        catch
        {
            // 回退到系统默认图标
        }
        return null;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (!_exiting)
        {
            try { _voice?.Dispose(); } catch { }
            try { _tray?.Dispose(); } catch { }
            SingleInstance.Dispose();
        }
        base.OnExit(e);
    }
}
