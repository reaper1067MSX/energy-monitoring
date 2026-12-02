using ScottPlot;
using VoltTray.Poc.Shared.Presentation;
using VoltTray.Poc.Shared.Telemetry;
using VoltTray.Poc.Shared.Tokens;

namespace VoltTray.Poc.WebView2.Popover;

internal static class ScottPlotSvgChartBuilder
{
    private const int ChartWidthPx = 344;
    private const int ChartHeightPx = 68;

    public static string BuildFiveDaySvg(IReadOnlyList<FiveDayBarSlotState> slots, PocThemePalette palette)
    {
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(palette);

        using var plot = new Plot();
        plot.Layout.Frameless();
        plot.FigureBackground.Color = Colors.Transparent;
        plot.DataBackground.Color = Colors.Transparent;
        plot.HideGrid();
        plot.Axes.Frameless();

        if (slots.Count > 0)
        {
            double maxKwh = PocLayoutTokens.HistoryBarMinMaxKwh;
            for (int i = 0; i < slots.Count; i++)
            {
                if (!slots[i].IsPcOff && slots[i].EnergyKwh > maxKwh)
                {
                    maxKwh = slots[i].EnergyKwh;
                }
            }

            double yMax = maxKwh * PocLayoutTokens.HistoryBarAxisTopHeadroom;
            double minVisibleKwh = yMax * (PocLayoutTokens.HistoryBarMinVisualHeight / PocLayoutTokens.HistoryBarMaxAreaHeight);

            var bars = new List<Bar>(slots.Count);
            for (int i = 0; i < slots.Count; i++)
            {
                FiveDayBarSlotState slot = slots[i];
                if (slot.IsPcOff)
                {
                    continue;
                }

                string hex = slot.Severity switch
                {
                    MetricSeverity.Critical => palette.Danger,
                    MetricSeverity.Medium => palette.Warning,
                    _ => palette.Ok
                };

                bars.Add(new Bar
                {
                    Position = i,
                    Value = Math.Max(slot.EnergyKwh, minVisibleKwh),
                    Size = PocLayoutTokens.HistoryBarWidthRatio,
                    LineWidth = 0f,
                    FillColor = ScottPlot.Color.FromHex(hex)
                });
            }

            if (bars.Count > 0)
            {
                plot.Add.Bars(bars);
            }

            plot.Axes.SetLimits(-0.5, slots.Count - 0.5, 0.0, yMax);
        }

        return plot.GetSvgXml(ChartWidthPx, ChartHeightPx);
    }
}
