using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace SigxorVoice.Input;

/// <summary>把识别结果输入到按下语音键前的目标窗口（剪贴板粘贴或逐字 SendInput）。</summary>
public sealed class TextInjector
{
    /// <summary>诊断日志回调（由语音服务在调试模式下写入 voice.log）。</summary>
    public Action<string>? Log { get; set; }

    public void CaptureTargetWindow() => TargetWindowTracker.Capture();

    public void RestoreTargetWindow() => TargetWindowTracker.Restore();

    public async Task InsertTextAsync(string text)
    {
        if (string.IsNullOrEmpty(text)) return;

        string? original = Win32Clipboard.GetText();
        try
        {
            if (!Win32Clipboard.TrySetText(text))
            {
                // 剪贴板被其它程序长时间占用时退回到逐字输入，至少把文字送到光标处。
                Log?.Invoke("写入剪贴板失败，改用逐字输入");
                await TypeTextCoreAsync(text, 0.005);
                return;
            }

            TargetWindowTracker.Restore();
            await Task.Delay(160);
            if (!TargetWindowTracker.IsForeground())
            {
                // 目标窗口可能被其它窗口抢到前台，再拉回一次。
                TargetWindowTracker.Restore();
                await Task.Delay(120);
            }

            bool pasted = Win32TextInput.Paste();
            Log?.Invoke(
                $"剪贴板粘贴{(pasted ? "成功" : "失败")}，目标窗口=0x{TargetWindowTracker.TargetWindow.ToInt64():X}" +
                $"，前台一致={TargetWindowTracker.IsForeground()}");
            if (!pasted)
            {
                // SendInput 被拒绝（例如低级钩子或安全策略拦截）时，直接向焦点控件投递 WM_PASTE。
                bool posted = TargetWindowTracker.PostPaste();
                Log?.Invoke($"WM_PASTE 兜底{(posted ? "成功" : "失败")}");
            }

            // 给目标程序留出读取剪贴板的时间：Electron / 浏览器等可能异步读取，
            // 过早恢复剪贴板会把刚写入的识别结果换掉，导致粘贴出旧内容或空内容。
            await Task.Delay(350);
        }
        finally
        {
            Win32Clipboard.RestoreText(original, text);
        }
    }

    public async Task TypeTextAsync(string text, double typingDelaySeconds)
    {
        if (string.IsNullOrEmpty(text)) return;

        TargetWindowTracker.Restore();
        await Task.Delay(120);
        if (!TargetWindowTracker.IsForeground())
        {
            TargetWindowTracker.Restore();
            await Task.Delay(80);
        }

        await TypeTextCoreAsync(text, typingDelaySeconds);
    }

    private static async Task TypeTextCoreAsync(string text, double typingDelaySeconds)
    {
        double delay = Math.Clamp(typingDelaySeconds, 0, 2);
        foreach (char ch in text)
        {
            if (ch == '\r') continue;
            if (ch == '\n')
                Win32TextInput.SendEnter();
            else if (ch == '\t')
                Win32TextInput.SendTab();
            else
                Win32TextInput.SendChar(ch);

            if (delay > 0)
                await Task.Delay(TimeSpan.FromSeconds(delay));
        }
    }
}

internal static class TargetWindowTracker
{
    private static IntPtr _targetWindow;
    private static IntPtr _targetFocus;
    private static readonly uint OwnProcessId = (uint)Process.GetCurrentProcess().Id;
    private const int SwRestore = 9;
    private const uint GaRoot = 2;
    private const uint WmPaste = 0x0302;

    public static IntPtr TargetWindow => _targetWindow;

    public static bool IsForeground() =>
        _targetWindow != IntPtr.Zero && GetForegroundWindow() == _targetWindow;

    public static void Capture()
    {
        IntPtr hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return;
        GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == OwnProcessId) return;
        _targetWindow = hwnd;
        // 同时记下当前焦点控件：语音识别期间目标窗口内部焦点可能变化，
        // 恢复时优先把焦点还给用户按下语音键时所在的输入框。
        _targetFocus = QueryFocusControl(hwnd);
    }

    public static void Restore()
    {
        if (_targetWindow == IntPtr.Zero) return;
        if (!IsWindow(_targetWindow))
        {
            _targetWindow = IntPtr.Zero;
            _targetFocus = IntPtr.Zero;
            return;
        }

        for (int attempt = 0; attempt < 3; attempt++)
        {
            if (GetForegroundWindow() != _targetWindow)
                ForceForeground();

            if (GetForegroundWindow() == _targetWindow)
            {
                FocusTargetControl();
                return;
            }

            Thread.Sleep(30);
        }

        FocusTargetControl();
    }

    /// <summary>向目标窗口的焦点控件投递 WM_PASTE（SendInput 失败时的兜底）。</summary>
    public static bool PostPaste()
    {
        if (_targetWindow == IntPtr.Zero || !IsWindow(_targetWindow)) return false;
        IntPtr focus = ResolveFocusControl();
        if (focus == IntPtr.Zero) return false;
        return PostMessage(focus, WmPaste, IntPtr.Zero, IntPtr.Zero);
    }

    private static void ForceForeground()
    {
        IntPtr foreground = GetForegroundWindow();
        uint foregroundThread = foreground != IntPtr.Zero
            ? GetWindowThreadProcessId(foreground, out _)
            : 0;
        uint targetThread = GetWindowThreadProcessId(_targetWindow, out _);
        uint currentThread = GetCurrentThreadId();

        bool attachedForeground = foregroundThread != 0 && foregroundThread != targetThread
            && AttachThreadInput(foregroundThread, targetThread, true);
        bool attachedCurrent = currentThread != targetThread
            && AttachThreadInput(currentThread, targetThread, true);
        try
        {
            if (IsIconic(_targetWindow))
                ShowWindow(_targetWindow, SwRestore);

            BringWindowToTop(_targetWindow);
            if (!SetForegroundWindow(_targetWindow))
                SwitchToThisWindow(_targetWindow, true);
        }
        finally
        {
            if (attachedCurrent)
                AttachThreadInput(currentThread, targetThread, false);
            if (attachedForeground)
                AttachThreadInput(foregroundThread, targetThread, false);
        }
    }

    private static void FocusTargetControl()
    {
        IntPtr focus = ResolveFocusControl();
        if (focus == IntPtr.Zero) return;

        uint targetThread = GetWindowThreadProcessId(_targetWindow, out _);
        uint currentThread = GetCurrentThreadId();
        bool attached = currentThread != targetThread
            && AttachThreadInput(currentThread, targetThread, true);
        try
        {
            SetFocus(focus);
        }
        finally
        {
            if (attached)
                AttachThreadInput(currentThread, targetThread, false);
        }
    }

    private static IntPtr ResolveFocusControl()
    {
        if (IsValidFocusControl(_targetFocus)) return _targetFocus;
        IntPtr focus = QueryFocusControl(_targetWindow);
        if (focus != IntPtr.Zero)
        {
            _targetFocus = focus;
            return focus;
        }
        // 拿不到焦点控件时退回到顶层窗口，Ctrl+V 仍会路由到窗口内部的焦点控件。
        return _targetWindow;
    }

    private static bool IsValidFocusControl(IntPtr hwnd) =>
        hwnd != IntPtr.Zero && IsWindow(hwnd) && GetAncestor(hwnd, GaRoot) == _targetWindow;

    private static IntPtr QueryFocusControl(IntPtr root)
    {
        uint thread = GetWindowThreadProcessId(root, out _);
        if (thread == 0) return IntPtr.Zero;

        var info = new GuiThreadInfo { cbSize = Marshal.SizeOf<GuiThreadInfo>() };
        if (!GetGUIThreadInfo(thread, ref info)) return IntPtr.Zero;

        IntPtr focus = info.hwndFocus;
        if (focus != IntPtr.Zero && IsWindow(focus) && GetAncestor(focus, GaRoot) == root)
            return focus;
        return IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThreadInfo
    {
        public int cbSize;
        public int flags;
        public IntPtr hwndActive;
        public IntPtr hwndFocus;
        public IntPtr hwndCapture;
        public IntPtr hwndMenuOwner;
        public IntPtr hwndMoveSize;
        public IntPtr hwndCaret;
        public Rect rcCaret;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int left;
        public int top;
        public int right;
        public int bottom;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern void SwitchToThisWindow(IntPtr hWnd, bool fAltTab);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr SetFocus(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool attach);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetGUIThreadInfo(uint idThread, ref GuiThreadInfo info);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}

internal static class Win32Clipboard
{
    private const uint CfUnicode = 13;
    private const uint GmemMoveable = 0x0002;
    private const int OpenRetries = 5;
    private const int RetryDelayMs = 20;

    public static string? GetText()
    {
        if (!TryOpenClipboard()) return null;
        try
        {
            IntPtr handle = GetClipboardData(CfUnicode);
            if (handle == IntPtr.Zero) return null;

            IntPtr pointer = GlobalLock(handle);
            if (pointer == IntPtr.Zero) return null;
            try { return Marshal.PtrToStringUni(pointer); }
            finally { GlobalUnlock(handle); }
        }
        finally { CloseClipboard(); }
    }

    /// <summary>写入剪贴板文本；剪贴板被其它进程短暂占用时自动重试。</summary>
    public static bool TrySetText(string text)
    {
        for (int attempt = 0; attempt < OpenRetries; attempt++)
        {
            if (TrySetTextOnce(text)) return true;
            if (attempt + 1 < OpenRetries)
                Thread.Sleep(RetryDelayMs);
        }
        return false;
    }

    private static bool TrySetTextOnce(string text)
    {
        if (!OpenClipboard(IntPtr.Zero)) return false;
        try
        {
            if (!EmptyClipboard()) return false;

            byte[] bytes = Encoding.Unicode.GetBytes(text + '\0');
            IntPtr hGlobal = GlobalAlloc(GmemMoveable, (UIntPtr)bytes.Length);
            if (hGlobal == IntPtr.Zero) return false;

            IntPtr target = GlobalLock(hGlobal);
            if (target == IntPtr.Zero)
            {
                GlobalFree(hGlobal);
                return false;
            }

            try { Marshal.Copy(bytes, 0, target, bytes.Length); }
            finally { GlobalUnlock(hGlobal); }

            if (SetClipboardData(CfUnicode, hGlobal) == IntPtr.Zero)
            {
                GlobalFree(hGlobal);
                return false;
            }
            return true;
        }
        finally { CloseClipboard(); }
    }

    /// <summary>
    /// 粘贴完成后恢复原剪贴板文本。仅当剪贴板里仍是本次写入的文本时才恢复，
    /// 避免把用户刚复制的内容覆盖掉。
    /// </summary>
    public static void RestoreText(string? original, string injected)
    {
        try
        {
            if (!string.Equals(GetText(), injected, StringComparison.Ordinal))
                return;

            if (!string.IsNullOrEmpty(original))
                TrySetText(original);
            else
                Clear();
        }
        catch
        {
        }
    }

    public static void Clear()
    {
        for (int attempt = 0; attempt < OpenRetries; attempt++)
        {
            if (!OpenClipboard(IntPtr.Zero))
            {
                Thread.Sleep(RetryDelayMs);
                continue;
            }
            try { EmptyClipboard(); }
            finally { CloseClipboard(); }
            return;
        }
    }

    private static bool TryOpenClipboard()
    {
        for (int attempt = 0; attempt < OpenRetries; attempt++)
        {
            if (OpenClipboard(IntPtr.Zero)) return true;
            if (attempt + 1 < OpenRetries)
                Thread.Sleep(RetryDelayMs);
        }
        return false;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetClipboardData(uint format, IntPtr hMem);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetClipboardData(uint format);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalFree(IntPtr hMem);
}

internal static class Win32TextInput
{
    private const uint InputKeyboard = 1;
    private const uint KeyEventFKeyUp = 0x0002;
    private const uint KeyEventFUnicode = 0x0004;
    private static readonly int InputSize = Marshal.SizeOf<Input>();
    private const ushort VkReturn = 0x0D;
    private const ushort VkTab = 0x09;

    public static void SendChar(char ch)
    {
        var inputs = new Input[2];
        inputs[0].type = InputKeyboard;
        inputs[0].Union.ki = new KeyboardInput { wScan = ch, dwFlags = KeyEventFUnicode };
        inputs[1].type = InputKeyboard;
        inputs[1].Union.ki = new KeyboardInput
        {
            wScan = ch,
            dwFlags = KeyEventFUnicode | KeyEventFKeyUp,
        };
        SendInput(2, inputs, InputSize);
    }

    public static void SendEnter() => SendKey(VkReturn);
    public static void SendTab() => SendKey(VkTab);

    /// <summary>发送 Ctrl+V；返回 SendInput 是否全部成功注入。</summary>
    public static bool Paste() => SendKeyCombo(0x11, 0x56);

    private static bool SendKey(ushort vk)
    {
        var inputs = new Input[2];
        inputs[0] = KeyDown(vk);
        inputs[1] = KeyUp(vk);
        return SendInput(2, inputs, InputSize) == inputs.Length;
    }

    private static bool SendKeyCombo(ushort modifier, ushort key)
    {
        var inputs = new Input[4];
        inputs[0] = KeyDown(modifier);
        inputs[1] = KeyDown(key);
        inputs[2] = KeyUp(key);
        inputs[3] = KeyUp(modifier);
        return SendInput(4, inputs, InputSize) == inputs.Length;
    }

    private static Input KeyDown(ushort vk) => new()
    {
        type = InputKeyboard,
        Union = new InputUnion
        {
            ki = new KeyboardInput { wVk = vk, wScan = (ushort)MapVirtualKey(vk, 0) },
        },
    };

    private static Input KeyUp(ushort vk) => new()
    {
        type = InputKeyboard,
        Union = new InputUnion
        {
            ki = new KeyboardInput
            {
                wVk = vk,
                wScan = (ushort)MapVirtualKey(vk, 0),
                dwFlags = KeyEventFKeyUp,
            },
        },
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HardwareInput
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamH;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MouseInput mi;
        [FieldOffset(0)] public KeyboardInput ki;
        [FieldOffset(0)] public HardwareInput hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint type;
        public InputUnion Union;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, Input[] inputs, int cbSize);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint uCode, uint uMapType);
}
