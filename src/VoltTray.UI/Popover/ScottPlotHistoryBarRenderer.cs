using System.Globalization;
using ScottPlot;
using SkiaSharp;
using VoltTray.Core.History;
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
        if (slots.Count == 0 || plotBounds.Width <= 4f || plotBounds.Height <= 24f)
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

        float valueTopPadding = 14f;
        float dayLabelBottomPadding = 14f;
        var barArea = new SKRect(
            plotBounds.Left,
            plotBounds.Top + valueTopPadding,
            plotBounds.Right,
            Math.Max(plotBounds.Top + valueTopPadding + 12f, plotBounds.Bottom - dayLabelBottomPadding));

        var plot = new Plot();
        plot.Layout.Frameless();
        plot.FigureBackground.Color = Colors.Transparent;
        plot.DataBackground.Color = Colors.Transparent;
        plot.HideGrid();
        plot.Axes.Frameless();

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
                Value = summary.EnergyKwh,
                Size = PopoverLayoutConstants.HistoryBarWidthRatio,
                LineWidth = 0f,
                FillColor = new Color(skTone.Red, skTone.Green, skTone.Blue, skTone.Alpha)
            });
        }

        if (bars.Count > 0)
        {
            plot.Add.Bars(bars);
        }

        plot.Axes.SetLimits(-0.5, slots.Count - 0.5, 0.0, maxKwh * PopoverLayoutConstants.HistoryBarAxisTopHeadroom);

        int renderW = Math.Max(1, (int)Math.Round(barArea.Width));
        int renderH = Math.Max(1, (int)Math.Round(barArea.Height));
        var chartInfo = new SKImageInfo(renderW, renderH, SKColorType.Bgra8888, SKAlphaType.Premul);
        using SKSurface? chartSurface = SKSurface.Create(chartInfo);
        if (chartSurface != null)
        {
            chartSurface.Canvas.Clear(SKColors.Transparent);
            plot.Render(chartSurface.Canvas, renderW, renderH);
            using SKImage chartImage = chartSurface.Snapshot();
            canvas.DrawImage(chartImage, barArea.Left, barArea.Top, SKSamplingOptions.Default);
        }

        float colW = plotBounds.Width / slots.Count;
        float barW = Math.Min(34f, colW - 10f);
        float maxScaleY = (float)(maxKwh * PopoverLayoutConstants.HistoryBarAxisTopHeadroom);

        for (int i = 0; i < slots.Count; i++)
        {
            (DateOnly date, DailyTelemetrySummary? summary) = slots[i];
            float centerX = plotBounds.Left + (colW * i) + (colW / 2f);
            string dayLabel = i == slots.Count - 1
                ? "Today"
                : date.ToString("ddd", CultureInfo.InvariantCulture);

            if (summary is null || summary.EnergyKwh <= 0.0)
            {
                var offRect = new SKRect(centerX - (barW / 2f), barArea.Bottom - 4f, centerX + (barW / 2f), barArea.Bottom);
                using var offPaint = new SKPaint
                {
                    Color = SKColor.Parse(palette.Border).WithAlpha(120),
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = 1f,
                    PathEffect = SKPathEffect.CreateDash([3f, 2f], 0f),
                    IsAntialias = true
                };
                canvas.DrawRoundRect(offRect, 2f, 2f, offPaint);
                canvas.DrawText("—", centerX, barArea.Bottom - 8f, SKTextAlign.Center, microFont, mutedPaint);
            }
            else
            {
                float barTop = barArea.Bottom - Math.Max(4f, (float)(summary.EnergyKwh / maxScaleY) * barArea.Height);
                SKColor barColor = HistoryCardRenderer.ResolveKwhColor(summary.EnergyKwh, palette);
                string barLabel = summary.EnergyKwh < 1.0
                    ? string.Create(CultureInfo.InvariantCulture, $"{(int)Math.Round(summary.EnergyKwh * 1000.0)}w")
                    : summary.EnergyKwh.ToString("0.0", CultureInfo.InvariantCulture);
                using var valPaint = new SKPaint { Color = barColor, IsAntialias = true };
                canvas.DrawText(barLabel, centerX, Math.Max(plotBounds.Top + 10f, barTop - 4f), SKTextAlign.Center, microFont, valPaint);
            }

            canvas.DrawText(dayLabel, centerX, plotBounds.Bottom - 2f, SKTextAlign.Center, microFont, mutedPaint);
        }
    }
}
