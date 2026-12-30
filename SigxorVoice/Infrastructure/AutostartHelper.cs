using System.IO;
using Microsoft.Win32;

namespace SigxorVoice.Infrastructure;

/// <summary>开机自启：写入 HKCU\Software\Microsoft\Windows\CurrentVersion\Run。</summary>
public static class AutostartHelper
{
    public const string AppName = "SigxorVoice";
    private const string KeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>开机自启参数：只驻留托盘并启动语音服务，不弹主窗口。</summary>
    public const string SilentArgument = "--silent";

    public static void Set(bool enable)
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath, true);
        if (key is null)
            return;

        if (enable)
        {
            string? exePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
                return;
            key.SetValue(AppName, $"\"{exePath}\" {SilentArgument}");
        }
        else
        {
            key.DeleteValue(AppName, false);
        }
    }

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath, false);
        return key?.GetValue(AppName) is not null;
    }
}
