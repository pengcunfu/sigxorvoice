using SigXorVoice.Models;
using SigXorVoice.Services;

namespace SigXorVoice.Tests;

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
}
