using System.IO;

namespace SigxorVoice.Infrastructure;

/// <summary>应用数据目录：文档\FNSoftware\SigxorVoice（与 DevEnv / SigXor 同一提供商根目录）。</summary>
public static class AppPaths
{
    public const string VendorName = "FNSoftware";
    public const string ProductName = "SigxorVoice";

    private static readonly string DocumentsDirectory =
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    public static string DataDirectory { get; } = Path.Combine(DocumentsDirectory, VendorName, ProductName);
    public static string SettingsPath => Path.Combine(DataDirectory, "settings.json");
    public static string LogDirectory => Path.Combine(DataDirectory, "Logs");
    public static string ModelsDirectory => Path.Combine(DataDirectory, "Models");
    public static string SpeechModelsDirectory => Path.Combine(ModelsDirectory, "Speech");
    public static string AudioDirectory => Path.Combine(DataDirectory, "Audio");
    public static string CrashLogPath => Path.Combine(DataDirectory, "crash.log");

    /// <summary>标识改名前的应用数据目录（原 SigXorVoice）：设置与模型只读复用，不改动旧目录。</summary>
    public static string LegacyProductDataDirectory { get; } = Path.Combine(
        DocumentsDirectory, VendorName, "SigXorVoice");

    public static string LegacyProductSettingsPath => Path.Combine(LegacyProductDataDirectory, "settings.json");
    public static string LegacyProductSpeechDirectory => Path.Combine(LegacyProductDataDirectory, "Models", "Speech");

    /// <summary>DevEnv / SigXor 的语音设置与模型目录（只读复用，避免重复下载约 200 MB 模型）。</summary>
    public static string LegacySigXorDataDirectory { get; } = Path.Combine(
        DocumentsDirectory, VendorName, "SigXor");

    public static string LegacySigXorSpeechDirectory => Path.Combine(LegacySigXorDataDirectory, "Models", "Speech");
    public static string LegacyDevEnvSpeechDirectory { get; } = Path.Combine(
        DocumentsDirectory, VendorName, "DevEnv", "Models", "Speech");

    private static readonly object Sync = new();
    private static bool _ensured;

    public static void EnsureCreated()
    {
        lock (Sync)
        {
            if (_ensured) return;
            Directory.CreateDirectory(DataDirectory);
            Directory.CreateDirectory(LogDirectory);
            Directory.CreateDirectory(ModelsDirectory);
            Directory.CreateDirectory(SpeechModelsDirectory);
            Directory.CreateDirectory(AudioDirectory);
            _ensured = true;
        }
    }
}
