using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace SigxorVoice.Infrastructure;

/// <summary>单实例：二次启动时通过命名事件唤醒已有主窗。</summary>
internal static class SingleInstance
{
    private const string MutexName = @"Local\FNSoftware.SigxorVoice.SingleInstance";
    private const string ActivateEventName = @"Local\FNSoftware.SigxorVoice.Activate";

    private static Mutex? _mutex;
    private static EventWaitHandle? _activateEvent;
    private static CancellationTokenSource? _cts;

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(uint dwProcessId);

    public static bool TryStartAsPrimary()
    {
        _mutex = new Mutex(true, MutexName, out bool createdNew);
        if (createdNew)
        {
            _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
            return true;
        }

        try
        {
            using EventWaitHandle activate = EventWaitHandle.OpenExisting(ActivateEventName);
            AllowSetForegroundWindow(0xffffffff);
            activate.Set();
        }
        catch
        {
            // 主实例尚未挂上监听：忽略
        }

        _mutex.Dispose();
        _mutex = null;
        return false;
    }

    public static void StartActivateListener(Dispatcher dispatcher, Action onActivate)
    {
        if (_activateEvent is null) return;
        _cts = new CancellationTokenSource();
        CancellationToken token = _cts.Token;
        EventWaitHandle handle = _activateEvent;

        _ = Task.Run(() =>
        {
            WaitHandle[] handles = [handle, token.WaitHandle];
            while (!token.IsCancellationRequested)
            {
                int index;
                try
                {
                    index = WaitHandle.WaitAny(handles);
                }
                catch
                {
                    break;
                }

                if (index != 0) break;
                try
                {
                    dispatcher.BeginInvoke(onActivate);
                }
                catch
                {
                    break;
                }
            }
        }, token);
    }

    public static void Dispose()
    {
        try { _cts?.Cancel(); } catch { }
        _cts?.Dispose();
        _cts = null;
        try { _activateEvent?.Dispose(); } catch { }
        _activateEvent = null;
        try { _mutex?.Dispose(); } catch { }
        _mutex = null;
    }
}
