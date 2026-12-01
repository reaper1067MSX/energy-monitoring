using SkiaSharp;

namespace VoltTray.UI.Popover;

/// <summary>
/// Renders the floating dark hover tooltip bubble inside the Popover surface matching volttray_ui_studio.html.
/// </summary>
internal static class PopoverTooltipOverlayRenderer
{
    public static void Draw(
        SKCanvas canvas,
        PopoverTooltipHitZone zone,
        int canvasWidth,
        int canvasHeight,
        SKTypeface regularTypeface)
    {
        if (string.IsNullOrWhiteSpace(zone.Text))
        {
            return;
        }

        using var font = new SKFont(regularTypeface, PopoverLayoutConstants.PopoverTooltipFontSize);
        float maxTextWidth = PopoverLayoutConstants.PopoverTooltipMaxWidth - (PopoverLayoutConstants.PopoverTooltipPadX * 2f);
        List<string> lines = WrapLines(zone.Text, font, maxTextWidth);

        float widestLine = 0f;
        foreach (string line in lines)
        {
            widestLine = Math.Max(widestLine, font.MeasureText(line));
        }

        float bubbleWidth = Math.Min(
            PopoverLayoutConstants.PopoverTooltipMaxWidth,
            widestLine + (PopoverLayoutConstants.PopoverTooltipPadX * 2f));
        float bubbleHeight = (lines.Count * PopoverLayoutConstants.PopoverTooltipLineHeight) + (PopoverLayoutConstants.PopoverTooltipPadY * 2f);

        float anchorCenterX = (zone.Bounds.Left + zone.Bounds.Right) / 2f;
        float left = Math.Clamp(
            anchorCenterX - (bubbleWidth / 2f),
            PopoverLayoutConstants.PopoverTooltipEdgeMargin,
            Math.Max(PopoverLayoutConstants.PopoverTooltipEdgeMargin, canvasWidth - bubbleWidth - PopoverLayoutConstants.PopoverTooltipEdgeMargin));

        float top = zone.Bounds.Top - bubbleHeight - PopoverLayoutConstants.PopoverTooltipGap;
        if (top < PopoverLayoutConstants.PopoverTooltipEdgeMargin)
        {
            top = Math.Min(
                canvasHeight - bubbleHeight - PopoverLayoutConstants.PopoverTooltipEdgeMargin,
                zone.Bounds.Bottom + PopoverLayoutConstants.PopoverTooltipGap);
        }

        var bubbleRect = new SKRect(left, top, left + bubbleWidth, top + bubbleHeight);
        using var shadowPaint = new SKPaint
        {
            Color = SKColors.Black.WithAlpha(PopoverLayoutConstants.PopoverTooltipShadowAlpha),
            MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, PopoverLayoutConstants.PopoverTooltipShadowBlur),
            IsAntialias = true
        };
        var shadowRect = bubbleRect;
        shadowRect.Offset(0f, PopoverLayoutConstants.PopoverTooltipShadowOffsetY);
        canvas.DrawRoundRect(shadowRect, PopoverLayoutConstants.PopoverTooltipRadius, PopoverLayoutConstants.PopoverTooltipRadius, shadowPaint);

        using var bgPaint = new SKPaint
        {
            Color = SKColor.Parse(PopoverLayoutConstants.PopoverTooltipBgHex),
            IsAntialias = true
        };
        canvas.DrawRoundRect(bubbleRect, PopoverLayoutConstants.PopoverTooltipRadius, PopoverLayoutConstants.PopoverTooltipRadius, bgPaint);

        using var borderPaint = new SKPaint
        {
            Color = SKColors.White.WithAlpha(PopoverLayoutConstants.PopoverTooltipBorderAlpha),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = PopoverLayoutConstants.StrokeThin,
            IsAntialias = true
        };
        canvas.DrawRoundRect(bubbleRect, PopoverLayoutConstants.PopoverTooltipRadius, PopoverLayoutConstants.PopoverTooltipRadius, borderPaint);

        using var textPaint = new SKPaint
        {
            Color = SKColor.Parse(PopoverLayoutConstants.PopoverTooltipTextHex),
            IsAntialias = true
        };
        SKFontMetrics metrics = font.Metrics;
        float lineCenterOffset = PopoverLayoutConstants.PopoverTooltipLineHeight / 2f;
        float baselineShift = (metrics.Ascent + metrics.Descent) / 2f;

        for (int i = 0; i < lines.Count; i++)
        {
            float lineCenterY = bubbleRect.Top + PopoverLayoutConstants.PopoverTooltipPadY + (i * PopoverLayoutConstants.PopoverTooltipLineHeight) + lineCenterOffset;
            canvas.DrawText(
                lines[i],
                bubbleRect.Left + PopoverLayoutConstants.PopoverTooltipPadX,
                lineCenterY - baselineShift,
                SKTextAlign.Left,
                font,
                textPaint);
        }
    }

    private static List<string> WrapLines(string text, SKFont font, float maxWidth)
    {
        var lines = new List<string>();
        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return lines;
        }

        string current = words[0];
        for (int i = 1; i < words.Length; i++)
        {
            string candidate = $"{current} {words[i]}";
            if (font.MeasureText(candidate) <= maxWidth)
            {
                current = candidate;
            }
            else
            {
                lines.Add(current);
                current = words[i];
            }
        }

        lines.Add(current);
        return lines;
    }
}
