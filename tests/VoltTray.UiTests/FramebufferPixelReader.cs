using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace VoltTray.UiTests;

internal static class FramebufferPixelReader
{
    public static Color ReadPixelColor(WriteableBitmap bitmap, int x, int y)
    {
        using ILockedFramebuffer fb = bitmap.Lock();
        int bytesPerPixel = fb.RowBytes / fb.Size.Width;
        int offset = (y * fb.RowBytes) + (x * bytesPerPixel);
        byte b0 = Marshal.ReadByte(fb.Address, offset);
        byte b1 = Marshal.ReadByte(fb.Address, offset + 1);
        byte b2 = Marshal.ReadByte(fb.Address, offset + 2);
        byte b3 = Marshal.ReadByte(fb.Address, offset + 3);

        if (fb.Format == PixelFormat.Bgra8888)
        {
            return Color.FromArgb(b3, b2, b1, b0);
        }

        if (fb.Format == PixelFormat.Rgba8888)
        {
            return Color.FromArgb(b3, b0, b1, b2);
        }

        throw new NotSupportedException($"Unsupported framebuffer format: {fb.Format}");
    }

    public static List<Color> ReadRegionPixels(WriteableBitmap bitmap, PixelRect region)
    {
        using ILockedFramebuffer fb = bitmap.Lock();
        int bytesPerPixel = fb.RowBytes / fb.Size.Width;
        bool isBgra = fb.Format == PixelFormat.Bgra8888;
        if (!isBgra && fb.Format != PixelFormat.Rgba8888)
        {
            throw new NotSupportedException($"Unsupported framebuffer format: {fb.Format}");
        }

        int startX = Math.Max(0, region.X);
        int startY = Math.Max(0, region.Y);
        int endX = Math.Min(fb.Size.Width, region.Right);
        int endY = Math.Min(fb.Size.Height, region.Bottom);

        var pixels = new List<Color>(Math.Max(0, (endX - startX) * (endY - startY)));
        for (int y = startY; y < endY; y++)
        {
            for (int x = startX; x < endX; x++)
            {
                int offset = (y * fb.RowBytes) + (x * bytesPerPixel);
                byte b0 = Marshal.ReadByte(fb.Address, offset);
                byte b1 = Marshal.ReadByte(fb.Address, offset + 1);
                byte b2 = Marshal.ReadByte(fb.Address, offset + 2);
                byte b3 = Marshal.ReadByte(fb.Address, offset + 3);
                pixels.Add(isBgra ? Color.FromArgb(b3, b2, b1, b0) : Color.FromArgb(b3, b0, b1, b2));
            }
        }

        return pixels;
    }

    public static bool ColorApproximatelyMatches(Color actual, Color expected, int tolerance = 18) =>
        actual.A >= 160 &&
        Math.Abs(actual.R - expected.R) <= tolerance &&
        Math.Abs(actual.G - expected.G) <= tolerance &&
        Math.Abs(actual.B - expected.B) <= tolerance;
}
