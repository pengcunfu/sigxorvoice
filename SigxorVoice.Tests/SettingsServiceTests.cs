using SigxorVoice.Models;
using SigxorVoice.Services;

namespace SigxorVoice.Tests;

public class SettingsServiceTests
{
    [Fact]
    public void Normalize_FillsNullVoiceAndFixesInvalidValues()
    {
        var settings = new AppSettings
        {
            Voice = new VoiceSettings
            {
                Shortcut = "weird",
                Language = "fr",
                HoldThresholdSeconds = 99,
                TypingDelay = -5,
                SampleRate = 44100,
                Channels = 2,
                BitDepth = 24,
                Engine = "other",
            },
        };

        SettingsService.Normalize(settings);

        Assert.Equal(ShortcutDefinition.RightAlt, settings.Voice.Shortcut);
        Assert.Equal("auto", settings.Voice.Language);
        Assert.Equal(5, settings.Voice.HoldThresholdSeconds);
        Assert.Equal(0, settings.Voice.TypingDelay);
        Assert.Equal(16000, settings.Voice.SampleRate);
        Assert.Equal(1, settings.Voice.Channels);
        Assert.Equal(16, settings.Voice.BitDepth);
        Assert.Equal("sensevoice", settings.Voice.Engine);
    }

    [Fact]
    public void Normalize_HandlesNaN()
    {
        var settings = new AppSettings
        {
            Voice = new VoiceSettings
            {
                HoldThresholdSeconds = double.NaN,
                TypingDelay = double.PositiveInfinity,
            },
        };

        SettingsService.Normalize(settings);

        Assert.Equal(0.4, settings.Voice.HoldThresholdSeconds);
        Assert.Equal(0.05, settings.Voice.TypingDelay);
    }

    [Theory]
    [InlineData("zh", "zh-CN")]
    [InlineData("zh-CN", "zh-CN")]
    [InlineData("EN", "en-US")]
    [InlineData("yue", "yue")]
    [InlineData("ja", "ja")]
    [InlineData("ko", "ko")]
    [InlineData(null, "auto")]
    public void NormalizeLanguage_ReturnsCanonicalValue(string? input, string expected)
    {
        Assert.Equal(expected, SettingsService.NormalizeLanguage(input));
    }

    [Fact]
    public void Current_ImportsVoiceSettingsFromFirstExistingLegacyPath()
    {
        string dir = Path.Combine(Path.GetTempPath(), "SigxorVoiceTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string legacyPath = Path.Combine(dir, "legacy-settings.json");
            File.WriteAllText(legacyPath, """
                {
                  "Voice": {
                    "Shortcut": "left-ctrl",
                    "HoldThresholdSeconds": 0.8,
                    "Language": "zh-CN"
                  }
                }
                """);

            var service = new SettingsService(
                Path.Combine(dir, "new-settings.json"),
                [Path.Combine(dir, "missing.json"), legacyPath]);

            Assert.Equal("left-ctrl", service.Current.Voice.Shortcut);
            Assert.Equal(0.8, service.Current.Voice.HoldThresholdSeconds);
            Assert.Equal("zh-CN", service.Current.Voice.Language);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Current_UsesDefaultsWhenLegacySettingsAreMissingOrCorrupted()
    {
        string dir = Path.Combine(Path.GetTempPath(), "SigxorVoiceTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string brokenPath = Path.Combine(dir, "broken.json");
            File.WriteAllText(brokenPath, "{ not json");

            var service = new SettingsService(
                Path.Combine(dir, "new-settings.json"),
                [Path.Combine(dir, "missing.json"), brokenPath]);

            Assert.Equal(ShortcutDefinition.RightAlt, service.Current.Voice.Shortcut);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
