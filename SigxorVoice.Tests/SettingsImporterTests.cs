using System.IO;
using System.Text;
using SigxorVoice.Services;

namespace SigxorVoice.Tests;

public class SettingsImporterTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "SigxorVoiceTests_" + Guid.NewGuid().ToString("N"));

    public SettingsImporterTests() => Directory.CreateDirectory(_tempDir);

    [Fact]
    public void TryImportLegacyVoice_ReadsVoiceSection()
    {
        string path = Path.Combine(_tempDir, "settings.json");
        File.WriteAllText(path, """
            {
              "TextFontFamily": "Consolas",
              "Voice": {
                "Shortcut": "left-ctrl",
                "HoldThresholdSeconds": 0.8,
                "Language": "zh-CN",
                "UseClipboard": false,
                "TypingDelay": 0.1,
                "DebugMode": true
              }
            }
            """, Encoding.UTF8);

        var voice = SettingsImporter.TryImportLegacyVoice(path);

        Assert.NotNull(voice);
        Assert.Equal("left-ctrl", voice!.Shortcut);
        Assert.Equal(0.8, voice.HoldThresholdSeconds);
        Assert.Equal("zh-CN", voice.Language);
        Assert.False(voice.UseClipboard);
        Assert.Equal(0.1, voice.TypingDelay);
        Assert.True(voice.DebugMode);
    }

    [Fact]
    public void TryImportLegacyVoice_ReturnsNullWhenMissing()
    {
        Assert.Null(SettingsImporter.TryImportLegacyVoice(Path.Combine(_tempDir, "missing.json")));
    }

    [Fact]
    public void TryImportLegacyVoice_ReturnsNullWhenNoVoiceSection()
    {
        string path = Path.Combine(_tempDir, "settings.json");
        File.WriteAllText(path, """{ "TextFontFamily": "Consolas" }""", Encoding.UTF8);

        Assert.Null(SettingsImporter.TryImportLegacyVoice(path));
    }

    [Fact]
    public void TryImportLegacyVoice_ReturnsNullWhenCorrupted()
    {
        string path = Path.Combine(_tempDir, "settings.json");
        File.WriteAllText(path, "{ not json", Encoding.UTF8);

        Assert.Null(SettingsImporter.TryImportLegacyVoice(path));
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
