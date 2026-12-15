using System.Runtime.InteropServices;
using SkiaSharp;
using VoltTray.Core.Telemetry;
using VoltTray.UI.Atoms;
using VoltTray.UI.Interop;
using VoltTray.UI.TaskbarPill;
using VoltTray.UI.Tokens.Primitives;

namespace VoltTray.UI.Tray;

/// <summary>
/// Renders anti-aliased 32-bpp premultiplied ARGB tray icons using Circular Status Ring (Style D)
/// SkiaSharp geometry, adapting stroke/accent contrast to Light and Dark taskbars.
/// </summary>
internal sealed class TrayIconRasterizer : ITrayIconRasterizer, IDisposable
{
    private bool _disposed;

    public static TrayIconRasterizer CreateDefault() => new();

    public int ResolvePhysicalSize(int dpi)
    {
        if (dpi >= Win32UiConstants.Dpi200)
        {
            return LayoutTokens.TrayIconPx[3];
        }

        if (dpi >= Win32UiConstants.Dpi150)
        {
            return LayoutTokens.TrayIconPx[2];
        }

        if (dpi >= Win32UiConstants.Dpi125)
        {
            return LayoutTokens.TrayIconPx[1];
        }

        return LayoutTokens.TrayIconPx[0];
    }

    public uint[] RenderArgbPixels(
        UpsOperationalState state,
        int batteryPct,
        int size,
        bool isLightTaskbar,
        bool hasUpdateAvailable = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        int clampedSize = Math.Max(LayoutTokens.TrayIconPx[0], size);
        using SKSurface surface = RenderSurface(state, batteryPct, clampedSize, isLightTaskbar, hasUpdateAvailable);
        var imageInfo = new SKImageInfo(clampedSize, clampedSize, SKColorType.Bgra8888, SKAlphaType.Premul);
        uint[] pixels = new uint[clampedSize * clampedSize];

        GCHandle handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            surface.ReadPixels(imageInfo, handle.AddrOfPinnedObject(), clampedSize * sizeof(uint), 0, 0);
        }
        finally
        {
            handle.Free();
        }

        return pixels;
    }

    public byte[] RenderPng(
        UpsOperationalState state,
        int batteryPct,
        int size,
        bool isLightTaskbar,
        bool hasUpdateAvailable = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        int clampedSize = Math.Max(LayoutTokens.TrayIconPx[0], size);
        using SKSurface surface = RenderSurface(state, batteryPct, clampedSize, isLightTaskbar, hasUpdateAvailable);
        using SKImage image = surface.Snapshot();
        using SKData data = image.Encode(SKEncodedImageFormat.Png, TrayIconRenderConstants.PngQuality);
        return data.ToArray();
    }

    public void Dispose()
    {
        _disposed = true;
    }

    private static SKSurface RenderSurface(
        UpsOperationalState state,
        int batteryPct,
        int size,
        bool isLightTaskbar,
        bool hasUpdateAvailable)
    {
        var imageInfo = new SKImageInfo(size, size, SKColorType.Bgra8888, SKAlphaType.Premul);
        SKSurface surface = SKSurface.Create(imageInfo)
            ?? throw new InvalidOperationException("Failed to allocate SkiaSharp tray icon surface.");

        SKCanvas canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        FluentBatteryCanvasRenderer.Draw(canvas, new SKRect(0, 0, size, size), state, batteryPct, isLightTaskbar);
        if (hasUpdateAvailable)
        {
            UpdateBadgePainter.PaintTrayBadge(canvas, size, isLightTaskbar);
        }

        return surface;
    }
}
