using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using SigXorVoice.Infrastructure;
using SigXorVoice.Models;
using SigXorVoice.Services;
using SigXorVoice.Voice;

namespace SigXorVoice.Views;

public partial class MainWindow : Window
{
    private sealed record Option(string Value, string Label)
    {
        // 自定义 ComboBox 模板直接显示选中项对象，ToString 保证显示的是中文标签而不是记录类型名。
        public override string ToString() => Label;
    }

    private static readonly IReadOnlyList<Option> LanguageOptions =
    [
        new("auto", "自动"),
        new("zh-CN", "中文"),
        new("en-US", "English"),
        new("yue", "粤语"),
        new("ja", "日语"),
        new("ko", "韩语"),
    ];

    private readonly SettingsService _settings;
    private readonly VoiceInputService _voice;
    private readonly DispatcherTimer _statusTimer;
    private bool _downloading;
    private CancellationTokenSource? _downloadCts;
    private bool _loadingSettings;
    private bool _checkingUpdate;
    private bool _downloadingUpdate;
    private UpdateInfo? _pendingUpdate;

    public bool AllowClose { get; set; }

    /// <summary>用户点击关闭（主窗口按设置隐藏到托盘或退出）。</summary>
    public event Action? CloseRequested;

    /// <summary>页脚「退出程序」：真正退出应用。</summary>
    public event Action? ExitRequested;

    public MainWindow(SettingsService settings, VoiceInputService voice)
    {
        _settings = settings;
        _voice = voice;
        InitializeComponent();

        VoiceShortcutCombo.ItemsSource = ShortcutDefinition.Options
            .Select(o => new Option(o.Value, o.Label))
            .ToList();
        VoiceShortcutCombo.DisplayMemberPath = nameof(Option.Label);
        VoiceShortcutCombo.SelectedValuePath = nameof(Option.Value);

        LanguageCombo.ItemsSource = LanguageOptions;
        LanguageCombo.DisplayMemberPath = nameof(Option.Label);
        LanguageCombo.SelectedValuePath = nameof(Option.Value);

        VersionText.Text = $"SigXorVoice v{VersionInfo.Version}";
        AboutDataPathText.Text = $"数据目录：{AppPaths.DataDirectory}";
        LoadSettingsToUi();
        UpdateUi();

        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _statusTimer.Tick += (_, _) => UpdateUi();
        _statusTimer.Start();
    }

    private Brush ResourceBrush(string key) => (Brush)FindResource(key);

    private void LoadSettingsToUi()
    {
        _loadingSettings = true;
        try
        {
            AppSettings s = _settings.Current;
            VoiceShortcutCombo.SelectedValue = ShortcutDefinition.NormalizeVoiceShortcut(s.Voice.Shortcut);
            LanguageCombo.SelectedValue = SettingsService.NormalizeLanguage(s.Voice.Language);
            UseClipboardCheck.IsChecked = s.Voice.UseClipboard;
            AutoStartServiceCheck.IsChecked = s.Voice.AutoStartService;
            AutoStartWindowsCheck.IsChecked = s.AutoStartWithWindows;
            ShowNotificationsCheck.IsChecked = s.ShowNotifications;
            MinimizeToTrayCheck.IsChecked = s.MinimizeToTray;
            SaveAudioCheck.IsChecked = s.Voice.SaveAudioFiles;
            DebugModeCheck.IsChecked = s.Voice.DebugMode;
            AutoCheckUpdatesCheck.IsChecked = s.AutoCheckUpdates;
            HoldThresholdBox.Text = s.Voice.HoldThresholdSeconds.ToString("0.##", CultureInfo.InvariantCulture);
            TypingDelayBox.Text = s.Voice.TypingDelay.ToString("0.##", CultureInfo.InvariantCulture);
            RefreshShortcutHint();
        }
        finally
        {
            _loadingSettings = false;
        }
    }

    private void RefreshShortcutHint()
    {
        string shortcut = VoiceShortcutCombo.SelectedValue is string value
            ? ShortcutDefinition.FormatVoiceShortcut(value)
            : ShortcutDefinition.FormatVoiceShortcut(_settings.Current.Voice.Shortcut);
        ShortcutHintText.Text = $"按住{shortcut}说话，松开自动识别并输入；轻按一次开始/结束录音。";
    }

    private void UpdateUi()
    {
        VoiceServiceStatus status = _voice.Status;
        bool modelInstalled = SpeechModelManager.IsInstalled;
        bool ownModel = SpeechModelManager.FindModelDirectory(AppPaths.SpeechModelsDirectory) is not null;

        StatusMessage.Text = status.Message;

        string badge;
        Brush stateBrush;
        if (status.IsProcessing)
        {
            badge = "正在识别";
            stateBrush = ResourceBrush("WarningBrush");
        }
        else if (status.IsRecording)
        {
            badge = "正在录音";
            stateBrush = ResourceBrush("AccentBrush");
        }
        else if (status.IsRunning)
        {
            badge = "运行中";
            stateBrush = ResourceBrush("SuccessBrush");
        }
        else
        {
            badge = modelInstalled ? "未运行" : "未就绪";
            stateBrush = ResourceBrush("TextSecondaryBrush");
        }

        StatusBadgeText.Text = badge;
        StatusBadgeText.Foreground = stateBrush;
        StatusDot.Fill = stateBrush;

        StartButton.IsEnabled = modelInstalled && !status.IsRunning && !status.IsProcessing && !_voice.IsStarting;
        StopButton.IsEnabled = status.IsRunning || status.IsRecording || status.IsProcessing || _voice.IsStarting;

        ModelStatusText.Text = SpeechModelManager.StatusText;
        ModelStatusText.Foreground = modelInstalled
            ? ResourceBrush("SuccessBrush")
            : ResourceBrush("TextSecondaryBrush");
        if (modelInstalled)
        {
            string? dir = SpeechModelManager.ResolveModelDirectory();
            ModelDetailText.Text =
                $"模型目录：{dir}（{SpeechModelManager.FormatSize(SpeechModelManager.GetSizeOnDisk())}）";
        }
        else
        {
            ModelDetailText.Text = "未下载（约 230 MB）";
        }

        DownloadModelButton.IsEnabled = !modelInstalled && !_downloading;
        DeleteModelButton.IsEnabled = ownModel && !_downloading && !status.IsRecording && !status.IsProcessing;
        OpenModelFolderButton.IsEnabled = !_downloading;

        RollbackButton.Visibility = UpdateService.HasRollbackBackup ? Visibility.Visible : Visibility.Collapsed;

        RefreshShortcutHint();
        UpdateHomeOverview(modelInstalled);
    }

    private void UpdateHomeOverview(bool modelInstalled)
    {
        string shortcut = VoiceShortcutCombo.SelectedValue as string ?? _settings.Current.Voice.Shortcut;
        HomeShortcutText.Text = ShortcutDefinition.FormatVoiceShortcut(shortcut);

        string language = LanguageCombo.SelectedValue as string ?? _settings.Current.Voice.Language;
        HomeLanguageText.Text = LanguageOptions.FirstOrDefault(o => o.Value == language)?.Label ?? language;

        HomeModelText.Text = modelInstalled ? "已就绪" : "未下载";
        HomeModelText.Foreground = modelInstalled
            ? ResourceBrush("SuccessBrush")
            : ResourceBrush("TextSecondaryBrush");
    }

    private void VoiceShortcutCombo_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_loadingSettings) return;
        RefreshShortcutHint();
    }

    private void ExitButton_Click(object sender, RoutedEventArgs e) => ExitRequested?.Invoke();

    private async void StartButton_Click(object sender, RoutedEventArgs e)
    {
        await _voice.StartServiceAsync();
        UpdateUi();
    }

    private void StopButton_Click(object sender, RoutedEventArgs e)
    {
        _voice.StopService();
        UpdateUi();
    }

    private async void DownloadModelButton_Click(object sender, RoutedEventArgs e)
    {
        if (_downloading) return;

        _downloading = true;
        _downloadCts = new CancellationTokenSource();
        DownloadPanel.Visibility = Visibility.Visible;
        DownloadProgress.IsIndeterminate = false;
        DownloadProgress.Value = 0;
        DownloadProgressText.Text = "准备下载...";
        DownloadProgressText.Foreground = ResourceBrush("TextSecondaryBrush");
        UpdateUi();

        var progress = new Progress<ModelDownloadProgress>(p =>
        {
            if (p.IsIndeterminate)
            {
                DownloadProgress.IsIndeterminate = true;
                DownloadProgressText.Text = p.Message;
            }
            else
            {
                DownloadProgress.IsIndeterminate = false;
                DownloadProgress.Value = Math.Clamp(p.Percent, 0, 100);
                DownloadProgressText.Text = p.Percent >= 0 ? $"{p.Message}（{p.Percent}%）" : p.Message;
            }
        });

        try
        {
            bool ok = await SpeechModelManager.DownloadAsync(progress, _downloadCts.Token);
            DownloadProgress.IsIndeterminate = false;
            if (ok)
            {
                DownloadProgress.Value = 100;
                DownloadProgressText.Text = "SenseVoice 模型已就绪";
                DownloadProgressText.Foreground = ResourceBrush("SuccessBrush");
                if (_settings.Current.Voice.AutoStartService && !_voice.IsRunning)
                    _ = _voice.StartServiceAsync(notify: false);
            }
            else
            {
                DownloadProgressText.Text = "模型下载失败，请检查网络后重试";
                DownloadProgressText.Foreground = ResourceBrush("DangerBrush");
            }
        }
        catch (OperationCanceledException)
        {
            DownloadProgress.IsIndeterminate = false;
            DownloadProgressText.Text = "已取消下载";
            DownloadProgressText.Foreground = ResourceBrush("TextSecondaryBrush");
        }
        catch (Exception ex)
        {
            DownloadProgress.IsIndeterminate = false;
            DownloadProgressText.Text = $"模型下载失败：{ex.Message}";
            DownloadProgressText.Foreground = ResourceBrush("DangerBrush");
        }
        finally
        {
            _downloading = false;
            _downloadCts?.Dispose();
            _downloadCts = null;
            UpdateUi();
        }
    }

    private void DeleteModelButton_Click(object sender, RoutedEventArgs e)
    {
        MessageBoxResult result = MessageBox.Show(
            this,
            "确定删除 SenseVoice 模型吗？删除后需要重新下载才能使用语音输入。",
            "SigXorVoice",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes) return;

        _voice.StopService(notify: false);
        if (SpeechModelManager.Delete(out string? error))
        {
            DownloadPanel.Visibility = Visibility.Collapsed;
        }
        else
        {
            MessageBox.Show(this, error ?? "删除模型失败", "SigXorVoice", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        UpdateUi();
    }

    private void OpenModelFolderButton_Click(object sender, RoutedEventArgs e)
    {
        try { SpeechModelManager.OpenFolder(); }
        catch (Exception ex) { ShowOpenFolderError(ex); }
    }

    private void OpenLogFolderButton_Click(object sender, RoutedEventArgs e) => OpenFolder(AppPaths.LogDirectory);

    private void OpenDataFolderButton_Click(object sender, RoutedEventArgs e) => OpenFolder(AppPaths.DataDirectory);

    private void OpenFolder(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{directory}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ShowOpenFolderError(ex);
        }
    }

    private void ShowOpenFolderError(Exception ex)
    {
        MessageBox.Show(this, $"无法打开目录：{ex.Message}", "SigXorVoice", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (!double.TryParse(HoldThresholdBox.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double hold)
            || hold < 0.1 || hold > 5)
        {
            ShowSaveError("长按阈值需在 0.1–5 秒之间");
            return;
        }

        if (!double.TryParse(TypingDelayBox.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double delay)
            || delay < 0 || delay > 2)
        {
            ShowSaveError("输入延迟需在 0–2 秒之间");
            return;
        }

        AppSettings settings = _settings.Current;
        string oldLanguage = settings.Voice.Language;

        settings.Voice.Shortcut = ShortcutDefinition.NormalizeVoiceShortcut(
            VoiceShortcutCombo.SelectedValue as string ?? settings.Voice.Shortcut);
        settings.Voice.Language = SettingsService.NormalizeLanguage(
            LanguageCombo.SelectedValue as string ?? settings.Voice.Language);
        settings.Voice.UseClipboard = UseClipboardCheck.IsChecked == true;
        settings.Voice.AutoStartService = AutoStartServiceCheck.IsChecked == true;
        settings.Voice.SaveAudioFiles = SaveAudioCheck.IsChecked == true;
        settings.Voice.DebugMode = DebugModeCheck.IsChecked == true;
        settings.Voice.HoldThresholdSeconds = hold;
        settings.Voice.TypingDelay = delay;
        settings.AutoStartWithWindows = AutoStartWindowsCheck.IsChecked == true;
        settings.ShowNotifications = ShowNotificationsCheck.IsChecked == true;
        settings.MinimizeToTray = MinimizeToTrayCheck.IsChecked == true;
        settings.AutoCheckUpdates = AutoCheckUpdatesCheck.IsChecked == true;

        try
        {
            _settings.Save();
            AutostartHelper.Set(settings.AutoStartWithWindows);
        }
        catch (Exception ex)
        {
            ShowSaveError($"保存失败：{ex.Message}");
            return;
        }

        SaveResultText.Foreground = ResourceBrush("SuccessBrush");
        SaveResultText.Text = "设置已保存并生效";
        LoadSettingsToUi();
        UpdateUi();

        // 识别语言在引擎初始化时读取：运行中切换语言时重启一次服务让新设置生效。
        if (!string.Equals(oldLanguage, settings.Voice.Language, StringComparison.Ordinal)
            && (_voice.IsRunning || _voice.IsStarting))
        {
            _voice.StopService(notify: false);
            _ = _voice.StartServiceAsync(notify: false);
        }
    }

    private void ShowSaveError(string message)
    {
        SaveResultText.Foreground = ResourceBrush("DangerBrush");
        SaveResultText.Text = message;
    }

    // ---------- 检查更新 / 回滚 ----------

    /// <summary>启动时自动检查发现新版本：在「关于」页提示（不直接弹窗打扰）。</summary>
    public void ShowPendingUpdate(UpdateInfo info)
    {
        _pendingUpdate = info;
        SetUpdateStatus($"发现新版本 v{info.Version}（当前 v{VersionInfo.Version}），点击「检查更新」即可下载并升级。", "AccentBrush");
    }

    /// <summary>托盘菜单「检查更新」：切到「关于」页并立即检查。</summary>
    public void CheckForUpdatesFromMenu()
    {
        AboutTab.IsSelected = true;
        _ = CheckForUpdatesAsync();
    }

    private async void CheckUpdateButton_Click(object sender, RoutedEventArgs e) => await CheckForUpdatesAsync();

    public async Task CheckForUpdatesAsync()
    {
        if (_checkingUpdate || _downloadingUpdate)
            return;

        _checkingUpdate = true;
        UpdateBusyUi();
        UpdateProgressPanel.Visibility = Visibility.Collapsed;
        SetUpdateStatus("正在检查更新...", "TextSecondaryBrush");

        try
        {
            var service = new UpdateService();
            UpdateInfo? info = await service.CheckForUpdatesAsync();
            if (info is null)
            {
                _pendingUpdate = null;
                SetUpdateStatus($"已是最新版本（v{VersionInfo.Version}）", "SuccessBrush");
                return;
            }

            _pendingUpdate = info;
            MessageBoxResult ask = MessageBox.Show(
                this,
                $"发现新版本 v{info.Version}（当前 v{VersionInfo.Version}）。\n\n是否立即下载并更新？更新完成后程序会自动重启。",
                "SigXorVoice 更新",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (ask != MessageBoxResult.Yes)
            {
                SetUpdateStatus($"发现新版本 v{info.Version}，已跳过本次更新", "TextSecondaryBrush");
                return;
            }

            await DownloadAndApplyAsync(service, info);
        }
        catch (Exception ex)
        {
            SetUpdateStatus($"检查更新失败：{ex.Message}", "DangerBrush");
        }
        finally
        {
            _checkingUpdate = false;
            UpdateBusyUi();
        }
    }

    private async Task DownloadAndApplyAsync(UpdateService service, UpdateInfo info)
    {
        _downloadingUpdate = true;
        UpdateBusyUi();
        UpdateProgressPanel.Visibility = Visibility.Visible;
        UpdateProgress.IsIndeterminate = false;
        UpdateProgress.Value = 0;
        SetUpdateStatus($"正在下载 v{info.Version}...", "TextSecondaryBrush");

        try
        {
            var progress = new Progress<int>(p =>
            {
                if (!_downloadingUpdate)
                    return;
                UpdateProgress.Value = Math.Clamp(p, 0, 100);
                SetUpdateStatus($"正在下载 v{info.Version}（{p}%）...", "TextSecondaryBrush");
            });

            string staged = await service.DownloadAsync(info, progress);
            UpdateProgress.Value = 100;
            SetUpdateStatus("下载完成，正在重启并应用更新...", "SuccessBrush");
            await Task.Delay(500);
            service.ApplyAndRestart(staged, info.Version, VersionInfo.Version);
        }
        catch (Exception ex)
        {
            UpdateProgressPanel.Visibility = Visibility.Collapsed;
            SetUpdateStatus($"更新失败：{ex.Message}", "DangerBrush");
        }
        finally
        {
            _downloadingUpdate = false;
            UpdateBusyUi();
        }
    }

    private void RollbackButton_Click(object sender, RoutedEventArgs e)
    {
        if (!UpdateService.HasRollbackBackup)
        {
            SetUpdateStatus("没有可回滚的备份版本", "TextSecondaryBrush");
            return;
        }

        MessageBoxResult ask = MessageBox.Show(
            this,
            $"确定回滚到更新前的上一版本吗？\n\n当前版本 v{VersionInfo.Version} 将被替换为备份版本，程序会自动重启。",
            "SigXorVoice 回滚",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (ask != MessageBoxResult.Yes)
            return;

        try
        {
            if (!new UpdateService().RollbackAndRestart())
                SetUpdateStatus("没有可回滚的备份版本", "TextSecondaryBrush");
        }
        catch (Exception ex)
        {
            SetUpdateStatus($"回滚失败：{ex.Message}", "DangerBrush");
        }
    }

    private void UpdateBusyUi()
    {
        CheckUpdateButton.IsEnabled = !_checkingUpdate && !_downloadingUpdate;
        RollbackButton.IsEnabled = !_checkingUpdate && !_downloadingUpdate;
    }

    private void SetUpdateStatus(string message, string brushKey)
    {
        UpdateStatusText.Text = message;
        UpdateStatusText.Foreground = ResourceBrush(brushKey);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true;
            CloseRequested?.Invoke();
            return;
        }

        _statusTimer.Stop();
        _downloadCts?.Cancel();
        base.OnClosing(e);
    }
}
