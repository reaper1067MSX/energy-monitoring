using SkiaSharp;
using VoltTray.Core.History;
using VoltTray.UI.Tokens.Themes;

namespace VoltTray.UI.Popover;

internal interface IHistoryBarChartRenderer
{
    void DrawFiveDayBars(
        SKCanvas canvas,
        SKRect plotBounds,
        IReadOnlyList<(DateOnly Date, DailyTelemetrySummary? Summary)> slots,
        ThemePalette palette,
        SKFont microFont,
        SKPaint mutedPaint);
}
