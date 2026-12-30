using System.IO;
using System.Text.Json;
using SigxorVoice.Infrastructure;
using SigxorVoice.Models;

namespace SigxorVoice.Services;

/// <summary>设置读写服务。</summary>
public sealed class SettingsService
{
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
    };

    private readonly object _lock = new();
    private readonly string _settingsPath;
    private readonly string[] _legacySettingsPaths;
    private AppSettings? _current;

    public SettingsService(string? settingsPath = null, string[]? legacySettingsPaths = null)
    {
        _settingsPath = settingsPath ?? AppPaths.SettingsPath;
        _legacySettingsPaths = legacySettingsPaths
            ??
            [
                AppPaths.LegacyProductSettingsPath,
                Path.Combine(AppPaths.LegacySigXorDataDirectory, "settings.json"),
            ];
    }

    public AppSettings Current
    {
        get
        {
            lock (_lock)
            {
                if (_current is not null) return _current;

                if (File.Exists(_settingsPath))
                {
                    try
                    {
                        string json = File.ReadAllText(_settingsPath);
                        _current = JsonSerializer.Deserialize<AppSettings>(json, ReadOptions);
                    }
                    catch
                    {
                        // 设置损坏时回退默认值
                    }
                }

                if (_current is null)
                {
                    _current = new AppSettings();
                    foreach (string legacyPath in _legacySettingsPaths)
                    {
                        VoiceSettings? legacy = SettingsImporter.TryImportLegacyVoice(legacyPath);
                        if (legacy is not null)
                        {
                            _current.Voice = legacy;
                            break;
                        }
                    }
                }

                Normalize(_current);
                return _current;
            }
        }
    }

    /// <summary>把设置规整到合法范围（损坏值回退默认）。纯函数，供单元测试。</summary>
    public static void Normalize(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Voice ??= new VoiceSettings();

        VoiceSettings voice = settings.Voice;
        voice.Shortcut = ShortcutDefinition.NormalizeVoiceShortcut(voice.Shortcut);
        voice.Engine = "sensevoice";
        voice.Language = NormalizeLanguage(voice.Language);

        if (double.IsNaN(voice.HoldThresholdSeconds) || double.IsInfinity(voice.HoldThresholdSeconds))
            voice.HoldThresholdSeconds = 0.4;
        else
            voice.HoldThresholdSeconds = Math.Clamp(voice.HoldThresholdSeconds, 0.1, 5);

        if (double.IsNaN(voice.TypingDelay) || double.IsInfinity(voice.TypingDelay))
            voice.TypingDelay = 0.05;
        else
            voice.TypingDelay = Math.Clamp(voice.TypingDelay, 0, 2);

        // SenseVoice 模型固定 16 kHz / 单声道 / 16 位
        voice.SampleRate = 16000;
        voice.Channels = 1;
        voice.BitDepth = 16;
    }

    public static string NormalizeLanguage(string? value) =>
        value?.Trim().ToLowerInvariant() switch
        {
            "zh-cn" or "zh" or "chinese" => "zh-CN",
            "en-us" or "en" or "english" => "en-US",
            "yue" or "cantonese" => "yue",
            "ja" or "jp" or "japanese" => "ja",
            "ko" or "kr" or "korean" => "ko",
            _ => "auto",
        };

    public void Save()
    {
        lock (_lock)
        {
            if (_current is null) return;
            Normalize(_current);
            Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath)!);
            string json = JsonSerializer.Serialize(_current, WriteOptions);
            string temp = _settingsPath + ".tmp";
            File.WriteAllText(temp, json);
            File.Move(temp, _settingsPath, overwrite: true);
        }
    }
}

/// <summary>首次启动时从改名前的 SigXorVoice 与 DevEnv / SigXor 的 settings.json 导入语音输入设置。</summary>
public static class SettingsImporter
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public static VoiceSettings? TryImportLegacyVoice(string legacySettingsPath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(legacySettingsPath) || !File.Exists(legacySettingsPath))
                return null;

            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(legacySettingsPath));
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return null;
            if (!document.RootElement.TryGetProperty("Voice", out JsonElement voice))
                return null;
            if (voice.ValueKind != JsonValueKind.Object)
                return null;

            return voice.Deserialize<VoiceSettings>(Options);
        }
        catch
        {
            return null;
        }
    }
}
