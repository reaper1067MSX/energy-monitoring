using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;
using VoltTray.Poc.Shared.Telemetry;
using VoltTray.Poc.Shared.Tokens;

namespace VoltTray.Poc.Avalonia.Tray;

internal sealed class TrayIconRenderer : IDisposable
{
    private const int LogicalViewBox = 24;
    private const int BytesPerPixel = 4;

    private UpsOperationalState? _lastState;
    private int _lastBatteryPct = -1;
    private bool? _lastIsLightTaskbar;
    private int _lastSizePx;
    private WriteableBitmap? _currentBitmap;
    private WindowIcon? _currentIcon;

    public WindowIcon? CurrentIcon => _currentIcon;

    public WindowIcon GetOrRenderIcon(UpsOperationalState state, int batteryPct, bool isLightTaskbar, int sizePx = 24)
    {
        int clampedPct = Math.Clamp(batteryPct, 0, 100);
        int clampedSize = Math.Clamp(sizePx, 16, 64);

        if (_currentIcon is not null &&
            _lastState == state &&
            _lastBatteryPct == clampedPct &&
            _lastIsLightTaskbar == isLightTaskbar &&
            _lastSizePx == clampedSize)
        {
            return _currentIcon;
        }

        WriteableBitmap nextBitmap = RenderWriteableBitmap(state, clampedPct, isLightTaskbar, clampedSize);
        var nextIcon = new WindowIcon(nextBitmap);

        _currentIcon = null;
        _currentBitmap?.Dispose();

        _currentBitmap = nextBitmap;
        _currentIcon = nextIcon;
        _lastState = state;
        _lastBatteryPct = clampedPct;
        _lastIsLightTaskbar = isLightTaskbar;
        _lastSizePx = clampedSize;

        return nextIcon;
    }

    public void Dispose()
    {
        _currentIcon = null;
        _currentBitmap?.Dispose();
        _currentBitmap = null;
    }

    private static WriteableBitmap RenderWriteableBitmap(
        UpsOperationalState state,
        int batteryPct,
        bool isLightTaskbar,
        int sizePx)
    {
        var imageInfo = new SKImageInfo(sizePx, sizePx, SKColorType.Bgra8888, SKAlphaType.Premul);
        using SKSurface surface = SKSurface.Create(imageInfo)
            ?? throw new InvalidOperationException("Failed to create SKSurface for tray icon.");

        SKCanvas canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        float scale = sizePx / (float)LogicalViewBox;
        canvas.Scale(scale, scale);

        SKColor trackColor = SKColor.Parse(isLightTaskbar ? "#33000000" : "#3DFFFFFF");
        SKColor strokeColor = SKColor.Parse(isLightTaskbar ? "#1E1E1E" : "#F4F4F5");
        SKColor accentColor = SKColor.Parse(PocThemePalette.GetTrayStateColor(state, isLightTaskbar ? PocThemeMode.Light : PocThemeMode.Dark));

        var ringRect = new SKRect(2.5f, 2.5f, 21.5f, 21.5f);
        using (var trackPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 2.6f,
            Color = trackColor
        })
        {
            canvas.DrawOval(ringRect, trackPaint);
        }

        double progress = state == UpsOperationalState.CommunicationsLost ? 0.0 : batteryPct / 100.0;
        if (progress > 0.0)
        {
            using var arcPaint = new SKPaint
            {
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 2.6f,
                StrokeCap = SKStrokeCap.Round,
                Color = accentColor
            };
            using var arcPath = new SKPath();
            arcPath.AddArc(ringRect, -90f, (float)(360.0 * progress));
            canvas.DrawPath(arcPath, arcPaint);
        }

        DrawCenterGlyph(canvas, state, accentColor, strokeColor);
        canvas.Flush();

        byte[] pixelBytes = new byte[sizePx * sizePx * BytesPerPixel];
        using SKPixmap pixmap = surface.PeekPixels();
        Marshal.Copy(pixmap.GetPixels(), pixelBytes, 0, pixelBytes.Length);

        var bitmap = new WriteableBitmap(
            new PixelSize(sizePx, sizePx),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Premul);

        using (ILockedFramebuffer framebuffer = bitmap.Lock())
        {
            Marshal.Copy(pixelBytes, 0, framebuffer.Address, pixelBytes.Length);
        }

        return bitmap;
    }

    private static void DrawCenterGlyph(SKCanvas canvas, UpsOperationalState state, SKColor accent, SKColor stroke)
    {
        switch (state)
        {
            case UpsOperationalState.LineNormal:
            {
                using var boltPaint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill, Color = accent };
                using var path = new SKPath();
                path.MoveTo(13f, 6.5f);
                path.LineTo(8.5f, 12.5f);
                path.LineTo(11.8f, 12.5f);
                path.LineTo(10.8f, 17.5f);
                path.LineTo(15.5f, 11.3f);
                path.LineTo(12.2f, 11.3f);
                path.Close();
                canvas.DrawPath(path, boltPaint);
                break;
            }
            case UpsOperationalState.OnBattery:
            case UpsOperationalState.BatteryLow:
            {
                using var pen = new SKPaint
                {
                    IsAntialias = true,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = 1.6f,
                    StrokeCap = SKStrokeCap.Round,
                    Color = accent
                };
                canvas.DrawRoundRect(new SKRect(8f, 8.5f, 16f, 15.5f), 1.4f, 1.4f, pen);
                canvas.DrawLine(11f, 7.2f, 13f, 7.2f, pen);
                break;
            }
            case UpsOperationalState.ChargingAvr:
            {
                using var pen = new SKPaint
                {
                    IsAntialias = true,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = 1.7f,
                    StrokeCap = SKStrokeCap.Round,
                    StrokeJoin = SKStrokeJoin.Round,
                    Color = accent
                };
                using var path = new SKPath();
                path.MoveTo(7.5f, 12f);
                path.LineTo(9.8f, 9.5f);
                path.LineTo(12.2f, 14.5f);
                path.LineTo(14.5f, 9.5f);
                path.LineTo(16.5f, 12f);
                canvas.DrawPath(path, pen);
                break;
            }
            case UpsOperationalState.Fault:
            {
                using var pen = new SKPaint
                {
                    IsAntialias = true,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = 1.8f,
                    StrokeCap = SKStrokeCap.Round,
                    Color = accent
                };
                canvas.DrawLine(12f, 8.2f, 12f, 13.0f, pen);
                canvas.DrawPoint(12f, 15.5f, pen);
                break;
            }
            case UpsOperationalState.Paused:
            {
                using var pen = new SKPaint
                {
                    IsAntialias = true,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = 2.0f,
                    StrokeCap = SKStrokeCap.Round,
                    Color = accent
                };
                canvas.DrawLine(10.2f, 9f, 10.2f, 15f, pen);
                canvas.DrawLine(13.8f, 9f, 13.8f, 15f, pen);
                break;
            }
            default:
            {
                using var pen = new SKPaint
                {
                    IsAntialias = true,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = 1.8f,
                    StrokeCap = SKStrokeCap.Round,
                    Color = stroke
                };
                canvas.DrawLine(9.5f, 9.5f, 14.5f, 14.5f, pen);
                canvas.DrawLine(14.5f, 9.5f, 9.5f, 14.5f, pen);
                break;
            }
        }
    }
}
