using SigxorVoice.Services;

namespace SigxorVoice.Tests;

public class ShortcutDefinitionTests
{
    [Theory]
    [InlineData(null, "right-alt")]
    [InlineData("", "right-alt")]
    [InlineData("unknown", "right-alt")]
    [InlineData("left-alt", "left-alt")]
    [InlineData("LALT", "left-alt")]
    [InlineData("right-ctrl", "right-ctrl")]
    [InlineData("rctrl", "right-ctrl")]
    [InlineData("left-ctrl", "left-ctrl")]
    [InlineData("caps-lock", "caps-lock")]
    [InlineData("CapsLock", "caps-lock")]
    public void NormalizeVoiceShortcut_ReturnsCanonicalValue(string? input, string expected)
    {
        Assert.Equal(expected, ShortcutDefinition.NormalizeVoiceShortcut(input));
    }

    [Theory]
    [InlineData("right-alt", "右 Alt")]
    [InlineData("left-alt", "左 Alt")]
    [InlineData("right-ctrl", "右 Ctrl")]
    [InlineData("left-ctrl", "左 Ctrl")]
    [InlineData("caps-lock", "Caps Lock")]
    public void FormatVoiceShortcut_ReturnsDisplayName(string input, string expected)
    {
        Assert.Equal(expected, ShortcutDefinition.FormatVoiceShortcut(input));
    }

    [Theory]
    [InlineData("right-alt", 0xA5)]
    [InlineData("left-alt", 0xA4)]
    [InlineData("right-ctrl", 0xA3)]
    [InlineData("left-ctrl", 0xA2)]
    [InlineData("caps-lock", 0x14)]
    public void ToVoiceVirtualKey_MapsShortcut(string input, int expected)
    {
        Assert.Equal(expected, ShortcutDefinition.ToVoiceVirtualKey(input));
    }

    [Theory]
    [InlineData(0x12, true, 0xA5)]
    [InlineData(0x12, false, 0xA4)]
    [InlineData(0x11, true, 0xA3)]
    [InlineData(0x11, false, 0xA2)]
    [InlineData(0x10, true, 0xA1)]
    [InlineData(0x10, false, 0xA0)]
    [InlineData(0x0D, false, 0x0D)]
    public void NormalizeModifierKey_FixesGenericModifiers(int virtualKey, bool extended, int expected)
    {
        Assert.Equal(expected, ShortcutDefinition.NormalizeModifierKey(virtualKey, extended));
    }
}
