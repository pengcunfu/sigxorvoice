using System.Runtime.InteropServices;

namespace SigxorVoice.Services;

/// <summary>全局低级键盘钩子：过滤注入事件，分发按下 / 抬起。</summary>
public sealed class GlobalHotkeyService : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;
    private const uint LLKHF_INJECTED = 0x10;
    private const uint LLKHF_EXTENDED = 0x01;

    /// <summary>仅自检使用：允许 SendInput / keybd_event 注入的按键进入热键路由。</summary>
    private static readonly bool AllowInjectedHotkeys = string.Equals(
        Environment.GetEnvironmentVariable("SIGXORVOICE_ALLOW_INJECTED_HOTKEYS"),
        "1",
        StringComparison.Ordinal);

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    private readonly LowLevelKeyboardProc _proc;
    private IntPtr _hookId;
    private long _lastEventTick;

    public Func<int, bool>? KeyDown;
    public Func<int, bool>? KeyUp;

    public bool IsInstalled => _hookId != IntPtr.Zero;

    public GlobalHotkeyService() => _proc = HookCallback;

    public bool Install()
    {
        if (_hookId != IntPtr.Zero) return true;
        _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);
        return _hookId != IntPtr.Zero;
    }

    public void Uninstall()
    {
        if (_hookId == IntPtr.Zero) return;
        UnhookWindowsHookEx(_hookId);
        _hookId = IntPtr.Zero;
    }

    /// <summary>
    /// 重新挂载钩子（必须在有消息泵的 UI 线程调用）。Windows 在低级钩子回调超过
    /// LowLevelHooksTimeout 时会静默卸载 WH_KEYBOARD_LL，且没有 API 能查询钩子是否还在；
    /// 宿主用定时器周期性调用这里，大约 15 秒内自动恢复。
    /// </summary>
    public bool Reinstall()
    {
        // 刚有按键（按住语音键、连续打字）时跳过这一轮，避免在按下与抬起之间换钩子。
        if (Environment.TickCount64 - Volatile.Read(ref _lastEventTick) < 1000)
            return IsInstalled;

        Uninstall();
        return Install();
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && lParam != IntPtr.Zero)
        {
            var data = Marshal.PtrToStructure<KbdLlHookStruct>(lParam);
            bool injected = (data.flags & LLKHF_INJECTED) != 0;

            if (!injected || AllowInjectedHotkeys)
            {
                Volatile.Write(ref _lastEventTick, Environment.TickCount64);
                bool isDown = wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN;
                bool isUp = wParam == (IntPtr)WM_KEYUP || wParam == (IntPtr)WM_SYSKEYUP;

                int vkCode = ShortcutDefinition.NormalizeModifierKey(
                    (int)data.vkCode, (data.flags & LLKHF_EXTENDED) != 0);

                // 处理器异常不能冒泡到低级钩子回调：既会让这次按键卡住，
                // 也可能让系统直接丢弃钩子。
                if (isDown && InvokeSafely(KeyDown, vkCode))
                    return (IntPtr)1;

                if (isUp && InvokeSafely(KeyUp, vkCode))
                    return (IntPtr)1;
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    private static bool InvokeSafely(Func<int, bool>? handler, int vkCode)
    {
        if (handler is null) return false;
        try
        {
            return handler(vkCode);
        }
        catch
        {
            return false;
        }
    }

    public void Dispose() => Uninstall();

    [StructLayout(LayoutKind.Sequential)]
    private struct KbdLlHookStruct
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);
}
