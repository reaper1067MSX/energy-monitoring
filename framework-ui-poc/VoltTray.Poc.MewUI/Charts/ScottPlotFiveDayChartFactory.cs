#if CHART_ENGINE_SCOTTPLOT
using Aprillz.MewUI.Skia.Controls;
using ScottPlot;
using SkiaSharp;
using VoltTray.Poc.Shared.Presentation;
using VoltTray.Poc.Shared.Telemetry;
using VoltTray.Poc.Shared.Tokens;
using SpColor = ScottPlot.Color;

namespace VoltTray.Poc.MewUI.Charts;

internal sealed class ScottPlotFiveDayChartFactory : IFiveDayChartFactory
{
    public FiveDayChartHandle Create()
    {
        IReadOnlyList<FiveDayBarSlotState> currentSlots = [];
        PocThemePalette currentPalette = PocThemePalette.Dark;

        var canvasView = new SkiaCanvasView
        {
            Height = 112
        };

        canvasView.PaintSurface += (canvas, info) =>
        {
            int width = info.Width;
            int height = info.Height;
            canvas.Clear(SKColors.Transparent);

            if (width <= 0 || height <= 0 || currentSlots.Count == 0)
            {
                return;
            }

            var plot = new Plot();
            plot.FigureBackground.Color = SpColor.FromHex("#00000000");
            plot.DataBackground.Color = SpColor.FromHex("#00000000");
            plot.Axes.Frameless();
            plot.HideGrid();

            double maxVal = PocLayoutTokens.HistoryBarMinMaxKwh;
            var bars = new List<Bar>(currentSlots.Count);
            var ticks = new Tick[currentSlots.Count];

            for (int i = 0; i < currentSlots.Count; i++)
            {
                FiveDayBarSlotState slot = currentSlots[i];
                double val = slot.IsPcOff ? 0d : slot.EnergyKwh;
                if (val > maxVal)
                {
                    maxVal = val;
                }

                string hex = slot.Severity switch
                {
                    MetricSeverity.Critical => currentPalette.Danger,
                    MetricSeverity.Medium => currentPalette.Warning,
                    _ => currentPalette.Ok
                };

                bars.Add(new Bar
                {
                    Position = i,
                    Value = val,
                    Size = PocLayoutTokens.HistoryBarWidthRatio,
                    FillColor = SpColor.FromHex(hex),
                    LineWidth = 0
                });

                ticks[i] = new Tick(i, slot.DayLabel);
            }

            var barPlot = plot.Add.Bars(bars);
            barPlot.ValueLabelStyle.IsVisible = false;
            plot.Axes.Bottom.TickGenerator = new ScottPlot.TickGenerators.NumericManual(ticks);
            plot.Axes.Bottom.TickLabelStyle.ForeColor = SpColor.FromHex(currentPalette.TextMuted);
            plot.Axes.Bottom.TickLabelStyle.FontSize = 10f;
            plot.Axes.Bottom.MajorTickStyle.Length = 0;
            plot.Axes.SetLimits(-0.6, currentSlots.Count - 0.4, 0, maxVal * PocLayoutTokens.HistoryBarAxisTopHeadroom);
            plot.Layout.Frameless();

            plot.Render(canvas, width, height);
        };

        void Update(IReadOnlyList<FiveDayBarSlotState> slots, PocThemePalette palette)
        {
            currentSlots = slots;
            currentPalette = palette;
            canvasView.InvalidateVisual();
        }

        return new FiveDayChartHandle(canvasView, Update);
    }
}
#endif
