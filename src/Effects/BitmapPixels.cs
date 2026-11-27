// SPDX-License-Identifier: GPL-3.0-or-later
using System.Drawing;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
namespace LumaFlow.Effects;

public static class BitmapPixels
{
    public static Vector3[] Read(Bitmap bitmap, byte[] buffer)
    {
        int rowBytes = checked(bitmap.Width * 4);
        if (buffer.Length < rowBytes * bitmap.Height)
            throw new ArgumentException("Pixel buffer is too small.");
        var colors = new Vector3[bitmap.Width * bitmap.Height];
        var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (int y = 0; y < bitmap.Height; y++)
            {
                Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), buffer, y * rowBytes, rowBytes);
                for (int x = 0; x < bitmap.Width; x++)
                {
                    int at = y * rowBytes + x * 4;
                    colors[y * bitmap.Width + x] = new(buffer[at + 2] / 255f, buffer[at + 1] / 255f, buffer[at] / 255f);
                }
            }
        }
        finally { bitmap.UnlockBits(data); }
        return colors;
    }
}
