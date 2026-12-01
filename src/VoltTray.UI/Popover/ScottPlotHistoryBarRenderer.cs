using System.Globalization;
using ScottPlot;
using SkiaSharp;
using VoltTray.Core.History;
using VoltTray.UI.Tokens;
using VoltTray.UI.Tokens.Themes;

namespace VoltTray.UI.Popover;

/// <summary>
/// Renders the 5-day daily energy bar chart onto SkiaSharp's SKCanvas using ScottPlot 5.
/// </summary>
internal sealed class ScottPlotHistoryBarRenderer : IHistoryBarChartRenderer
{
    public void DrawFiveDayBars(
        SKCanvas canvas,
        SKRect plotBounds,
        IReadOnlyList<(DateOnly Date, DailyTelemetrySummary? Summary)> slots,
        ThemePalette palette,
        SKFont microFont,
        SKPaint mutedPaint)
    {
        if (slots.Count == 0 ||
            plotBounds.Width <= PopoverLayoutConstants.HistoryBarMinBoundsWidth ||
            plotBounds.Height <= PopoverLayoutConstants.HistoryBarMinBoundsHeight)
        {
            return;
        }

        double maxKwh = PopoverLayoutConstants.HistoryBarMinMaxKwh;
        foreach ((_, DailyTelemetrySummary? summary) in slots)
        {
            if (summary != null && summary.EnergyKwh > maxKwh)
            {
                maxKwh = summary.EnergyKwh;
            }
        }

        float barAreaBottom = plotBounds.Bottom - PopoverLayoutConstants.HistoryBarDayLabelBottomPadding;
        float barAreaTop = Math.Max(
            plotBounds.Top + PopoverLayoutConstants.HistoryBarValueTopPadding,
            barAreaBottom - PopoverLayoutConstants.HistoryBarMaxAreaHeight);
        var barArea = new SKRect(
            plotBounds.Left,
            barAreaTop,
            plotBounds.Right,
            Math.Max(barAreaTop + PopoverLayoutConstants.HistoryBarMinAreaHeight, barAreaBottom));

        var plot = new Plot();
        plot.Layout.Frameless();
        plot.FigureBackground.Color = Colors.Transparent;
        plot.DataBackground.Color = Colors.Transparent;
        plot.HideGrid();
        plot.Axes.Frameless();

        double maxScaleY = maxKwh * PopoverLayoutConstants.HistoryBarAxisTopHeadroom;
        double minVisibleValue = maxScaleY * (PopoverLayoutConstants.HistoryBarMinVisualHeight / Math.Max(1f, barArea.Height));

        var bars = new List<Bar>(slots.Count);
        for (int i = 0; i < slots.Count; i++)
        {
            DailyTelemetrySummary? summary = slots[i].Summary;
            if (summary is null || summary.EnergyKwh <= 0.0)
            {
                continue;
            }

            SKColor skTone = HistoryCardRenderer.ResolveKwhColor(summary.EnergyKwh, palette);
            bars.Add(new Bar
            {
                Position = i,
                Value = Math.Max(summary.EnergyKwh, minVisibleValue),
                Size = PopoverLayoutConstants.HistoryBarWidthRatio,
                LineWidth = 0f,
                FillColor = new Color(skTone.Red, skTone.Green, skTone.Blue, skTone.Alpha)
            });
        }

        if (bars.Count > 0)
        {
            plot.Add.Bars(bars);
        }

        plot.Axes.SetLimits(
            -PopoverLayoutConstants.HistoryBarAxisHalfSlotPadding,
            slots.Count - PopoverLayoutConstants.HistoryBarAxisHalfSlotPadding,
            0.0,
            maxScaleY);

        float colW = plotBounds.Width / slots.Count;
        float pillW = Math.Min(PopoverLayoutConstants.HistoryBarMaxPillWidth, colW * PopoverLayoutConstants.HistoryBarWidthScreenRatio);

        int renderW = Math.Max(1, (int)Math.Round(barArea.Width));
        int renderH = Math.Max(1, (int)Math.Round(barArea.Height));
        var chartInfo = new SKImageInfo(renderW, renderH, SKColorType.Bgra8888, SKAlphaType.Premul);
        using SKSurface? chartSurface = SKSurface.Create(chartInfo);
        if (chartSurface != null && bars.Count > 0)
        {
            chartSurface.Canvas.Clear(SKColors.Transparent);
            plot.Render(chartSurface.Canvas, renderW, renderH);
            using SKImage chartImage = chartSurface.Snapshot();

            using var clipPath = BuildRoundedTopBarsClipPath(slots, barArea, colW, (float)maxScaleY);
            canvas.Save();
            canvas.ClipPath(clipPath, SKClipOperation.Intersect, antialias: true);
            canvas.DrawImage(chartImage, barArea.Left, barArea.Top, SKSamplingOptions.Default);
            canvas.Restore();
        }

        SKColor offColor = SKColor.Parse(palette.TextMuted);
        for (int i = 0; i < slots.Count; i++)
        {
            (DateOnly date, DailyTelemetrySummary? summary) = slots[i];
            float centerX = plotBounds.Left + (colW * i) + (colW / 2f);
            string dayLabel = i == slots.Count - 1
                ? LocalizationConstants.TodayShortLabel
                : date.ToString("ddd", CultureInfo.InvariantCulture);

            if (summary is null || summary.EnergyKwh <= 0.0)
            {
                float pillH = PopoverLayoutConstants.HistoryPcOffPillHeight;
                float pillR = PopoverLayoutConstants.HistoryPcOffPillRadius;
                var offRect = new SKRect(centerX - (pillW / 2f), barArea.Bottom - pillH, centerX + (pillW / 2f), barArea.Bottom);
                using var offFill = new SKPaint
                {
                    Color = offColor.WithAlpha(PopoverLayoutConstants.HistoryPcOffFillAlpha),
                    IsAntialias = true
                };
                canvas.DrawRoundRect(offRect, pillR, pillR, offFill);

                using var offStroke = new SKPaint
                {
                    Color = offColor.WithAlpha(PopoverLayoutConstants.HistoryPcOffStrokeAlpha),
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = PopoverLayoutConstants.StrokeThin,
                    PathEffect = SKPathEffect.CreateDash([PopoverLayoutConstants.HistoryPcOffDashOn, PopoverLayoutConstants.HistoryPcOffDashOff], 0f),
                    IsAntialias = true
                };
                canvas.DrawRoundRect(offRect, pillR, pillR, offStroke);
                canvas.DrawText(LocalizationConstants.PcOffDashSymbol, centerX, offRect.Top - PopoverLayoutConstants.HistoryPcOffEmDashGap, SKTextAlign.Center, microFont, mutedPaint);
            }
            else
            {
                float barH = Math.Max(PopoverLayoutConstants.HistoryBarMinVisualHeight, (float)(summary.EnergyKwh / maxScaleY) * barArea.Height);
                float barTop = barArea.Bottom - barH;
                SKColor barColor = HistoryCardRenderer.ResolveKwhColor(summary.EnergyKwh, palette);
                string barLabel = summary.EnergyKwh < 1.0
                    ? string.Create(CultureInfo.InvariantCulture, $"{(int)Math.Round(summary.EnergyKwh * PopoverLayoutConstants.WattHoursPerKwh)}w")
                    : summary.EnergyKwh.ToString("0.0", CultureInfo.InvariantCulture);
                using var valPaint = new SKPaint { Color = barColor, IsAntialias = true };
                canvas.DrawText(
                    barLabel,
                    centerX,
                    Math.Max(plotBounds.Top + PopoverLayoutConstants.HistoryBarLabelTopClamp, barTop - PopoverLayoutConstants.HistoryBarLabelGap),
                    SKTextAlign.Center,
                    microFont,
                    valPaint);
            }

            canvas.DrawText(dayLabel, centerX, plotBounds.Bottom - PopoverLayoutConstants.HistoryBarDayLabelBottomInset, SKTextAlign.Center, microFont, mutedPaint);
        }
    }

    private static SKPath BuildRoundedTopBarsClipPath(
        IReadOnlyList<(DateOnly Date, DailyTelemetrySummary? Summary)> slots,
        SKRect barArea,
        float colW,
        float maxScaleY)
    {
        var builder = new SKPathBuilder();
        float barW = colW * (float)PopoverLayoutConstants.HistoryBarWidthRatio;
        float radius = PopoverLayoutConstants.HistoryBarCornerRadius;
        SKPoint[] radii = [new(radius, radius), new(radius, radius), new(0f, 0f), new(0f, 0f)];

        for (int i = 0; i < slots.Count; i++)
        {
            DailyTelemetrySummary? summary = slots[i].Summary;
            if (summary is null || summary.EnergyKwh <= 0.0)
            {
                continue;
            }

            float centerX = barArea.Left + (colW * i) + (colW / 2f);
            float barH = Math.Max(PopoverLayoutConstants.HistoryBarMinVisualHeight, (float)(summary.EnergyKwh / maxScaleY) * barArea.Height);
            var barRect = new SKRect(centerX - (barW / 2f), barArea.Bottom - barH, centerX + (barW / 2f), barArea.Bottom);
            using var roundRect = new SKRoundRect();
            roundRect.SetRectRadii(barRect, radii);
            builder.AddRoundRect(roundRect);
        }

        return builder.Detach();
    }
}
