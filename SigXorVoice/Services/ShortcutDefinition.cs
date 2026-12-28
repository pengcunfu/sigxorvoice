namespace SigXorVoice.Services;

/// <summary>语音键定义：单键修饰键（右 Alt / 左 Alt / 右 Ctrl / 左 Ctrl / Caps Lock）。</summary>
public static class ShortcutDefinition
{
    public const string RightAlt = "right-alt";
    public const string LeftAlt = "left-alt";
    public const string RightCtrl = "right-ctrl";
    public const string LeftCtrl = "left-ctrl";
    public const string CapsLock = "caps-lock";

    public const int VkLeftAlt = 0xA4;
    public const int VkRightAlt = 0xA5;
    public const int VkLeftCtrl = 0xA2;
    public const int VkRightCtrl = 0xA3;
    public const int VkCapsLock = 0x14;

    /// <summary>设置页下拉框可选项（key 为规范化值）。</summary>
    public static IReadOnlyList<(string Value, string Label)> Options { get; } =
    [
        (RightAlt, "右 Alt（默认）"),
        (LeftAlt, "左 Alt"),
        (RightCtrl, "右 Ctrl"),
        (LeftCtrl, "左 Ctrl"),
        (CapsLock, "Caps Lock"),
    ];

    /// <summary>
    /// 把低级键盘钩子可能上报的通用修饰键码（VK_SHIFT / VK_CONTROL / VK_MENU）修正为
    /// 左右专用码。部分输入栈（远程桌面、键盘驱动、输入法）只给通用码，右 Alt 语音键
    /// 会因此永远不命中；扩展键标志 <c>LLKHF_EXTENDED</c> 可以区分右侧。
    /// </summary>
    public static int NormalizeModifierKey(int virtualKey, bool extended) => virtualKey switch
    {
        0x10 => extended ? 0xA1 : 0xA0,
        0x11 => extended ? 0xA3 : 0xA2,
        0x12 => extended ? 0xA5 : 0xA4,
        _ => virtualKey,
    };

    public static string NormalizeVoiceShortcut(string? value) =>
        value?.Trim().ToLowerInvariant() switch
        {
            "left-alt" or "lalt" or "leftalt" => LeftAlt,
            "right-ctrl" or "rctrl" or "rightctrl" => RightCtrl,
            "left-ctrl" or "lctrl" or "leftctrl" => LeftCtrl,
            "caps-lock" or "capslock" or "caps" => CapsLock,
            _ => RightAlt,
        };

    public static string FormatVoiceShortcut(string? value) =>
        NormalizeVoiceShortcut(value) switch
        {
            LeftAlt => "左 Alt",
            RightCtrl => "右 Ctrl",
            LeftCtrl => "左 Ctrl",
            CapsLock => "Caps Lock",
            _ => "右 Alt",
        };

    public static int ToVoiceVirtualKey(string? value) =>
        NormalizeVoiceShortcut(value) switch
        {
            LeftAlt => VkLeftAlt,
            RightCtrl => VkRightCtrl,
            LeftCtrl => VkLeftCtrl,
            CapsLock => VkCapsLock,
            _ => VkRightAlt,
        };
}
