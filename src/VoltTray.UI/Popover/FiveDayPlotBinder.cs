using ScottPlot;
using ScottPlot.Avalonia;
using SkiaSharp;
using VoltTray.UI.Models;
using VoltTray.UI.Tokens;
using VoltTray.UI.Tokens.Themes;

namespace VoltTray.UI.Popover;

internal static class FiveDayPlotBinder
{
    public static void Bind(
        AvaPlot plotControl,
        IReadOnlyList<FiveDaySlotItem> slots,
        UITheme theme)
    {
        ArgumentNullException.ThrowIfNull(plotControl);
        ArgumentNullException.ThrowIfNull(slots);

        Plot plot = plotControl.Plot;
        plot.Clear();
        plot.Layout.Frameless();
        plot.FigureBackground.Color = Colors.Transparent;
        plot.DataBackground.Color = Colors.Transparent;
        plot.HideGrid();
        plot.Axes.Frameless();
        plotControl.UserInputProcessor.Disable();

        if (slots.Count == 0)
        {
            plotControl.Refresh();
            return;
        }

        ThemePalette palette = DesignTokens.GetPalette(theme);
        double maxKwh = PopoverLayoutConstants.HistoryBarMinMaxKwh;
        for (int i = 0; i < slots.Count; i++)
        {
            if (!slots[i].IsPcOff && slots[i].EnergyKwh > maxKwh)
            {
                maxKwh = slots[i].EnergyKwh;
            }
        }

        double yMax = maxKwh * PopoverLayoutConstants.HistoryBarAxisTopHeadroom;
        double minVisibleKwh = yMax * (PopoverLayoutConstants.HistoryBarMinVisualHeight / PopoverLayoutConstants.HistoryBarMaxAreaHeight);

        var bars = new List<Bar>(slots.Count);
        for (int i = 0; i < slots.Count; i++)
        {
            FiveDaySlotItem slot = slots[i];
            if (slot.IsPcOff)
            {
                continue;
            }

            SKColor skColor = HistoryCardRenderer.ResolveKwhColor(slot.EnergyKwh, palette);
            bars.Add(new Bar
            {
                Position = i,
                Value = Math.Max(slot.EnergyKwh, minVisibleKwh),
                Size = PopoverLayoutConstants.HistoryBarWidthRatio,
                LineWidth = 0f,
                FillColor = new Color(skColor.Red, skColor.Green, skColor.Blue, skColor.Alpha)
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
            yMax);
        plotControl.Refresh();
    }

    public static void Clear(AvaPlot plotControl)
    {
        ArgumentNullException.ThrowIfNull(plotControl);
        plotControl.Plot.Clear();
        plotControl.Refresh();
    }
}
