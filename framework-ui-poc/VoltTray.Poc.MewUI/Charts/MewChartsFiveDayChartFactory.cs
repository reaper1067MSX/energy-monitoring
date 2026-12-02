#if CHART_ENGINE_MEWCHARTS
using Aprillz.MewUI;
using Aprillz.MewUI.MewCharts;
using Aprillz.MewUI.MewCharts.Painting;
using Aprillz.MewUI.MewCharts.Views;
using VoltTray.Poc.Shared.Presentation;
using VoltTray.Poc.Shared.Telemetry;
using VoltTray.Poc.Shared.Tokens;

namespace VoltTray.Poc.MewUI.Charts;

internal sealed class MewChartsFiveDayChartFactory : IFiveDayChartFactory
{
    public FiveDayChartHandle Create()
    {
        var chart = new CartesianChart
        {
            Height = 112
        };

        void Update(IReadOnlyList<FiveDayBarSlotState> slots, PocThemePalette palette)
        {
            double[] values = new double[slots.Count];
            string[] labels = new string[slots.Count];
            for (int i = 0; i < slots.Count; i++)
            {
                FiveDayBarSlotState slot = slots[i];
                values[i] = slot.IsPcOff ? 0d : slot.EnergyKwh;
                labels[i] = slot.DayLabel;
            }

            Color accent = Color.FromHex(palette.Accent);
            Color muted = Color.FromHex(palette.TextMuted);

            chart.Series =
            [
                new ColumnSeries<double>
                {
                    Values = values,
                    Fill = new SolidColorPaint(accent),
                    Rx = PocLayoutTokens.HistoryBarCornerRadius,
                    Ry = PocLayoutTokens.HistoryBarCornerRadius,
                    MaxBarWidth = PocLayoutTokens.HistoryBarMaxPillWidth
                }
            ];

            chart.XAxes =
            [
                new Axis
                {
                    Labels = labels,
                    LabelsPaint = new SolidColorPaint(muted),
                    TextSize = 10,
                    SeparatorsPaint = null
                }
            ];

            chart.YAxes =
            [
                new Axis
                {
                    IsVisible = false,
                    MinLimit = 0,
                    SeparatorsPaint = null
                }
            ];
        }

        return new FiveDayChartHandle(chart, Update);
    }
}
#endif
