namespace SigxorVoice.Infrastructure;

/// <summary>物理像素矩形（与 WPF 的设备无关像素区分）。</summary>
public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
    public bool IsEmpty => Width <= 0 || Height <= 0;

    public bool Contains(int x, int y) =>
        x >= X && x < Right && y >= Y && y < Bottom;

    public static int DipToPhysical(int value, double scale) =>
        (int)Math.Round(value * (scale <= 0 ? 1.0 : scale));
}
