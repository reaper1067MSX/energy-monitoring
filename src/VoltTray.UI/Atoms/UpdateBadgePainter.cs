using SkiaSharp;
using VoltTray.UI.Tokens.Primitives;
using VoltTray.UI.Tokens.Themes;

namespace VoltTray.UI.Atoms;

/// <summary>
/// Paints a crisp accent update indicator dot with a taskbar-matched cutout ring
/// in the top-right corner of tray icons and taskbar pills.
/// </summary>
internal static class UpdateBadgePainter
{
    public static void PaintTrayBadge(SKCanvas canvas, int size, bool isLightTaskbar)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        ThemePalette palette = isLightTaskbar ? LightThemeTokens.Palette : DarkThemeTokens.Palette;
        float dotRadius = Math.Max(2.2f, size * 0.16f);
        float ringRadius = dotRadius + Math.Max(1.0f, size * 0.05f);
        float cx = size - ringRadius - 0.5f;
        float cy = ringRadius + 0.5f;

        DrawBadge(canvas, cx, cy, dotRadius, ringRadius, palette);
    }

    public static void PaintPillBadge(SKCanvas canvas, int width, int height, bool isLightTaskbar, int dpi)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        ThemePalette palette = isLightTaskbar ? LightThemeTokens.Palette : DarkThemeTokens.Palette;
        float scale = Math.Max(1.0f, dpi / (float)LayoutTokens.DefaultDpi);
        float dotRadius = 3.0f * scale;
        float ringRadius = dotRadius + (1.25f * scale);
        float margin = 2.0f * scale;
        float cx = Math.Max(ringRadius, width - ringRadius - margin);
        float cy = Math.Min(height - ringRadius, ringRadius + margin);

        DrawBadge(canvas, cx, cy, dotRadius, ringRadius, palette);
    }

    private static void DrawBadge(
        SKCanvas canvas,
        float cx,
        float cy,
        float dotRadius,
        float ringRadius,
        ThemePalette palette)
    {
        using var ringPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = SKColor.Parse(palette.Taskbar)
        };
        canvas.DrawCircle(cx, cy, ringRadius, ringPaint);

        using var dotPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = SKColor.Parse(palette.Accent)
        };
        canvas.DrawCircle(cx, cy, dotRadius, dotPaint);
    }
}
