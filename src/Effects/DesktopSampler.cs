using System.Drawing;
using System.Runtime.InteropServices;
namespace LumaFlow.Effects;
/// <summary>Downsamples the desktop directly into the small sampling surface.</summary>
public static class DesktopSampler
{
    public static void Copy(Rectangle crop, Bitmap destination)
    {
        using var graphics = Graphics.FromImage(destination);
        var target = graphics.GetHdc();
        var source = GetDC(IntPtr.Zero);
        try
        {
            if (source == IntPtr.Zero)
                throw new IOException("Desktop capture is unavailable.");
            SetStretchBltMode(target, 4);
            SetBrushOrgEx(target, 0, 0, IntPtr.Zero);
            if (!StretchBlt(target, 0, 0, destination.Width, destination.Height, source, crop.X, crop.Y, crop.Width, crop.Height, 0x40CC0020))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }
        finally { if (source != IntPtr.Zero) ReleaseDC(IntPtr.Zero, source); graphics.ReleaseHdc(target); }
    }
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern int SetStretchBltMode(IntPtr dc, int mode);
    [DllImport("gdi32.dll")] private static extern bool SetBrushOrgEx(IntPtr dc, int x, int y, IntPtr previous);
    [DllImport("gdi32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool StretchBlt(IntPtr target, int x, int y, int width, int height, IntPtr source, int sx, int sy, int sw, int sh, uint operation);
}
