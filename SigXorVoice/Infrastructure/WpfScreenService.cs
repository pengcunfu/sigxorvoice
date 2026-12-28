using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace SigXorVoice.Infrastructure;

/// <summary>屏幕工作区与缩放比例查询（多屏 / 高 DPI）。</summary>
public sealed class WpfScreenService
{
    public PixelRect GetWorkingArea(Forms.Screen screen)
    {
        System.Drawing.Rectangle area = screen.WorkingArea;
        return new PixelRect(area.X, area.Y, area.Width, area.Height);
    }

    public PixelRect GetBounds(Forms.Screen screen)
    {
        System.Drawing.Rectangle bounds = screen.Bounds;
        return new PixelRect(bounds.X, bounds.Y, bounds.Width, bounds.Height);
    }

    public double GetScale(Forms.Screen screen)
    {
        PixelRect bounds = GetBounds(screen);
        return GetScaleForPoint(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
    }

    public double GetScaleForPoint(int x, int y)
    {
        try
        {
            IntPtr monitor = MonitorFromPoint(new NativePoint(x, y), MonitorDefaultToNearest);
            if (monitor == IntPtr.Zero) return 1.0;
            if (GetDpiForMonitor(monitor, MdtEffectiveDpi, out uint dpiX, out _) != 0 || dpiX == 0)
                return 1.0;
            return dpiX / 96.0;
        }
        catch
        {
            return 1.0;
        }
    }

    public Forms.Screen? GetScreenForRect(PixelRect rect)
    {
        foreach (Forms.Screen screen in Forms.Screen.AllScreens)
        {
            if (GetBounds(screen).Contains(rect.X + rect.Width / 2, rect.Y + rect.Height / 2))
                return screen;
        }
        return Forms.Screen.PrimaryScreen;
    }

    private const uint MonitorDefaultToNearest = 2;
    private const int MdtEffectiveDpi = 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;

        public NativePoint(int x, int y)
        {
            X = x;
            Y = y;
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(NativePoint pt, uint dwFlags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);
}
