namespace SigXorVoice.Models;

/// <summary>语音输入设置（沿用 DevEnv / SigXor 的字段命名，便于导入旧设置）。</summary>
public sealed class VoiceSettings
{
    public string Shortcut { get; set; } = "right-alt";
    public double HoldThresholdSeconds { get; set; } = 0.4;
    public string Engine { get; set; } = "sensevoice";
    public string Language { get; set; } = "auto";
    public bool UseClipboard { get; set; } = true;
    public double TypingDelay { get; set; } = 0.05;
    public int SampleRate { get; set; } = 16000;
    public int Channels { get; set; } = 1;
    public int BitDepth { get; set; } = 16;
    public bool AutoStartService { get; set; } = true;
    public bool DebugMode { get; set; }
    public bool SaveAudioFiles { get; set; }
}

public sealed class UiSettings
{
    public bool ShowNotifications { get; set; } = true;
    public bool MinimizeToTray { get; set; } = true;
}

/// <summary>应用设置（持久化到 文档\FNSoftware\SigXorVoice\settings.json）。</summary>
public sealed class AppSettings
{
    public bool AutoStartWithWindows { get; set; }
    public bool MinimizeToTray { get; set; } = true;
    public bool ShowNotifications { get; set; } = true;
    public bool AutoCheckUpdates { get; set; } = true;

    public VoiceSettings Voice { get; set; } = new();

    public bool IsNotificationEnabled => ShowNotifications && Voice is not null;
}
