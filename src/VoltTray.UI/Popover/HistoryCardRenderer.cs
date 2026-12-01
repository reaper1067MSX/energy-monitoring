using System.Globalization;
using SkiaSharp;
using VoltTray.Core.History;
using VoltTray.UI.Models;
using VoltTray.UI.Tokens;
using VoltTray.UI.Tokens.Primitives;
using VoltTray.UI.Tokens.Themes;

namespace VoltTray.UI.Popover;

internal static class HistoryCardRenderer
{
    private static readonly IHistoryBarChartRenderer BarChartRenderer = new ScottPlotHistoryBarRenderer();
    private static readonly string[] WeekdayHeaders = ["M", "T", "W", "T", "F", "S", "S"];

    public static void Draw(
        SKCanvas canvas,
        SKRect bounds,
        PopoverHitTestLayout layout,
        HistoryViewTab activeTab,
        TelemetryHistorySnapshot? history,
        ThemePalette palette,
        SKTypeface regularTypeface,
        SKTypeface semiBoldTypeface,
        SKTypeface boldTypeface)
    {
        float pad = PopoverLayoutConstants.HistoryCardPadding;
        float innerLeft = bounds.Left + pad;
        float innerRight = bounds.Right - pad;

        using var sectionFont = new SKFont(semiBoldTypeface, PopoverLayoutConstants.FontSectionSize);
        using var microFont = new SKFont(semiBoldTypeface, PopoverLayoutConstants.FontMicroLabelSize);
        using var metricFont = new SKFont(regularTypeface, PopoverLayoutConstants.FontMetricSize);
        using var kpiValueFont = new SKFont(boldTypeface, PopoverLayoutConstants.FontMetricSize);
        using var textPaint = new SKPaint { Color = SKColor.Parse(palette.Text), IsAntialias = true };
        using var mutedPaint = new SKPaint { Color = SKColor.Parse(palette.TextMuted), IsAntialias = true };

        SKFontMetrics sectionMetrics = sectionFont.Metrics;
        float titleCenterY = bounds.Top + pad + 8f;
        canvas.DrawText(
            LocalizationConstants.HistorySectionTitle,
            innerLeft,
            titleCenterY - ((sectionMetrics.Ascent + sectionMetrics.Descent) / 2f),
            SKTextAlign.Left,
            sectionFont,
            textPaint);

        var tabContainer = new SKRect(
            layout.HistoryTab5Days.Left - 3f,
            layout.HistoryTab5Days.Top - 2f,
            layout.HistoryTabOutages.Right + 3f,
            layout.HistoryTabOutages.Bottom + 2f);
        using var containerPaint = new SKPaint
        {
            Color = SKColor.Parse(palette.Border).WithAlpha(55),
            IsAntialias = true
        };
        canvas.DrawRoundRect(tabContainer, 7f, 7f, containerPaint);

        DrawTabPill(canvas, layout.HistoryTab5Days, LocalizationConstants.HistoryTab5DaysLabel, activeTab == HistoryViewTab.FiveDays, palette, microFont);
        DrawTabPill(canvas, layout.HistoryTabMonth, LocalizationConstants.HistoryTabMonthLabel, activeTab == HistoryViewTab.Month, palette, microFont);
        DrawTabPill(canvas, layout.HistoryTabOutages, LocalizationConstants.HistoryTabOutagesLabel, activeTab == HistoryViewTab.OutageDays, palette, microFont);

        IReadOnlyList<DailyTelemetrySummary> days = history?.RecentDays ?? [];
        IReadOnlyList<PowerOutageEvent> outages = history?.RecentOutages ?? [];

        switch (activeTab)
        {
            case HistoryViewTab.Month:
                DrawMonthCalendar(canvas, bounds, innerLeft, innerRight, days, palette, microFont, mutedPaint);
                DrawPeriodKpis(canvas, bounds, innerLeft, innerRight, days, 30, palette, microFont, kpiValueFont, mutedPaint);
                break;
            case HistoryViewTab.OutageDays:
                DrawOutageList(canvas, bounds, innerLeft, innerRight, outages, palette, metricFont, microFont, textPaint, mutedPaint);
                break;
            default:
                DrawFiveDayBars(canvas, bounds, innerLeft, innerRight, days, palette, microFont, mutedPaint);
                DrawPeriodKpis(canvas, bounds, innerLeft, innerRight, days, 5, palette, microFont, kpiValueFont, mutedPaint);
                break;
        }
    }

    private static void DrawTabPill(
        SKCanvas canvas,
        ViewRect rect,
        string label,
        bool isActive,
        ThemePalette palette,
        SKFont font)
    {
        var skRect = new SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom);
        if (isActive)
        {
            using var fillPaint = new SKPaint
            {
                Color = SKColor.Parse(palette.Text).WithAlpha(36),
                IsAntialias = true
            };
            canvas.DrawRoundRect(skRect, 5f, 5f, fillPaint);
        }

        SKColor textColor = isActive ? SKColor.Parse(palette.Text) : SKColor.Parse(palette.TextMuted);
        SKFontMetrics metrics = font.Metrics;
        float baseline = skRect.MidY - ((metrics.Ascent + metrics.Descent) / 2f);
        using var textPaint = new SKPaint { Color = textColor, IsAntialias = true };
        canvas.DrawText(label, skRect.MidX, baseline, SKTextAlign.Center, font, textPaint);
    }

    private static void DrawFiveDayBars(
        SKCanvas canvas,
        SKRect bounds,
        float innerLeft,
        float innerRight,
        IReadOnlyList<DailyTelemetrySummary> days,
        ThemePalette palette,
        SKFont microFont,
        SKPaint mutedPaint)
    {
        canvas.DrawText(LocalizationConstants.DailyEnergyLabel, innerLeft, bounds.Top + 46f, SKTextAlign.Left, microFont, mutedPaint);
        canvas.DrawText(LocalizationConstants.PcOffLegendLabel, innerRight, bounds.Top + 46f, SKTextAlign.Right, microFont, mutedPaint);

        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        var byDate = days.ToDictionary(d => d.Date);
        int slotCount = PopoverLayoutConstants.HistoryFiveDaySlots;
        var slots = new (DateOnly Date, DailyTelemetrySummary? Summary)[slotCount];
        for (int i = 0; i < slotCount; i++)
        {
            DateOnly date = today.AddDays(-(slotCount - 1 - i));
            byDate.TryGetValue(date, out DailyTelemetrySummary? summary);
            slots[i] = (date, summary);
        }

        float plotTop = bounds.Top + 54f;
        float plotBottom = bounds.Bottom - PopoverLayoutConstants.HistoryKpiFooterHeight - 10f;
        var plotBounds = new SKRect(innerLeft, plotTop, innerRight, Math.Max(plotTop + 30f, plotBottom));
        BarChartRenderer.DrawFiveDayBars(canvas, plotBounds, slots, palette, microFont, mutedPaint);
    }

    private static void DrawMonthCalendar(
        SKCanvas canvas,
        SKRect bounds,
        float innerLeft,
        float innerRight,
        IReadOnlyList<DailyTelemetrySummary> days,
        ThemePalette palette,
        SKFont microFont,
        SKPaint mutedPaint)
    {
        canvas.DrawText(LocalizationConstants.MonthlyCalendarLabel, innerLeft, bounds.Top + 46f, SKTextAlign.Left, microFont, mutedPaint);
        DrawMonthLegend(canvas, innerRight, bounds.Top + 46f, palette, microFont, mutedPaint);

        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        var firstOfMonth = new DateOnly(today.Year, today.Month, 1);
        int daysInMonth = DateTime.DaysInMonth(today.Year, today.Month);
        int startCol = ((int)firstOfMonth.DayOfWeek + 6) % PopoverLayoutConstants.HistoryCalendarCols;
        var byDate = days.ToDictionary(d => d.Date);

        float totalW = innerRight - innerLeft;
        int cols = PopoverLayoutConstants.HistoryCalendarCols;
        float gap = PopoverLayoutConstants.HistoryCalendarCellGap;
        float cellW = (totalW - (gap * (cols - 1))) / cols;

        float weekdayY = bounds.Top + 66f;
        for (int c = 0; c < cols; c++)
        {
            float colCenterX = innerLeft + (c * (cellW + gap)) + (cellW / 2f);
            canvas.DrawText(WeekdayHeaders[c], colCenterX, weekdayY, SKTextAlign.Center, microFont, mutedPaint);
        }

        int rows = (startCol + daysInMonth + cols - 1) / cols;
        float gridTop = bounds.Top + 74f;
        float gridBottom = bounds.Bottom - PopoverLayoutConstants.HistoryKpiFooterHeight - 10f;
        float availableH = Math.Max(40f, gridBottom - gridTop);
        float cellH = Math.Min(PopoverLayoutConstants.HistoryCalendarCellHeight, (availableH - (gap * Math.Max(0, rows - 1))) / Math.Max(1, rows));
        SKFontMetrics microMetrics = microFont.Metrics;

        for (int day = 1; day <= daysInMonth; day++)
        {
            int slotIndex = startCol + (day - 1);
            int row = slotIndex / cols;
            int col = slotIndex % cols;
            float left = innerLeft + (col * (cellW + gap));
            float top = gridTop + (row * (cellH + gap));
            var cellRect = new SKRect(left, top, left + cellW, top + cellH);
            string dayText = day.ToString(CultureInfo.InvariantCulture);
            float textBaseline = cellRect.MidY - ((microMetrics.Ascent + microMetrics.Descent) / 2f);

            var date = new DateOnly(today.Year, today.Month, day);
            if (!byDate.TryGetValue(date, out DailyTelemetrySummary? summary) || summary.EnergyKwh <= 0.0)
            {
                using var offFill = new SKPaint
                {
                    Color = SKColor.Parse(palette.TextMuted).WithAlpha(18),
                    IsAntialias = true
                };
                canvas.DrawRoundRect(cellRect, PopoverLayoutConstants.HistoryCalendarCellRadius, PopoverLayoutConstants.HistoryCalendarCellRadius, offFill);

                using var offStroke = new SKPaint
                {
                    Color = SKColor.Parse(palette.TextMuted).WithAlpha(95),
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = PopoverLayoutConstants.StrokeThin,
                    PathEffect = SKPathEffect.CreateDash([3f, 2f], 0f),
                    IsAntialias = true
                };
                canvas.DrawRoundRect(cellRect, PopoverLayoutConstants.HistoryCalendarCellRadius, PopoverLayoutConstants.HistoryCalendarCellRadius, offStroke);
                canvas.DrawText(dayText, cellRect.MidX, textBaseline, SKTextAlign.Center, microFont, mutedPaint);
            }
            else
            {
                SKColor tone = ResolveKwhColor(summary.EnergyKwh, palette);
                using var fillPaint = new SKPaint { Color = tone.WithAlpha(52), IsAntialias = true };
                canvas.DrawRoundRect(cellRect, PopoverLayoutConstants.HistoryCalendarCellRadius, PopoverLayoutConstants.HistoryCalendarCellRadius, fillPaint);

                using var borderPaint = new SKPaint
                {
                    Color = tone.WithAlpha(135),
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = PopoverLayoutConstants.StrokeThin,
                    IsAntialias = true
                };
                canvas.DrawRoundRect(cellRect, PopoverLayoutConstants.HistoryCalendarCellRadius, PopoverLayoutConstants.HistoryCalendarCellRadius, borderPaint);

                using var dayPaint = new SKPaint { Color = tone, IsAntialias = true };
                canvas.DrawText(dayText, cellRect.MidX, textBaseline, SKTextAlign.Center, microFont, dayPaint);

                if (summary.OutageCount > 0)
                {
                    using var dotPaint = new SKPaint { Color = SKColor.Parse(palette.Danger), IsAntialias = true };
                    canvas.DrawCircle(cellRect.Right - 4.5f, cellRect.Top + 4.5f, PopoverLayoutConstants.HistoryOutageDotRadius, dotPaint);
                }
            }
        }
    }

    private static void DrawMonthLegend(
        SKCanvas canvas,
        float rightEdge,
        float baselineY,
        ThemePalette palette,
        SKFont microFont,
        SKPaint mutedPaint)
    {
        float outageTextW = microFont.MeasureText(LocalizationConstants.MonthCalendarLegendOutageLabel);
        float outageTextX = rightEdge;
        canvas.DrawText(LocalizationConstants.MonthCalendarLegendOutageLabel, outageTextX, baselineY, SKTextAlign.Right, microFont, mutedPaint);

        float dotRadius = PopoverLayoutConstants.HistoryOutageDotRadius;
        float dotX = outageTextX - outageTextW - 6f - dotRadius;
        float dotY = baselineY - 3.2f;
        using var dotPaint = new SKPaint { Color = SKColor.Parse(palette.Danger), IsAntialias = true };
        canvas.DrawCircle(dotX, dotY, dotRadius, dotPaint);

        float sepW = microFont.MeasureText(LocalizationConstants.MonthCalendarLegendSeparator);
        float sepX = dotX - dotRadius - 8f;
        canvas.DrawText(LocalizationConstants.MonthCalendarLegendSeparator, sepX, baselineY, SKTextAlign.Right, microFont, mutedPaint);

        float offTextW = microFont.MeasureText(LocalizationConstants.MonthCalendarLegendOffLabel);
        float offTextX = sepX - sepW - 8f;
        canvas.DrawText(LocalizationConstants.MonthCalendarLegendOffLabel, offTextX, baselineY, SKTextAlign.Right, microFont, mutedPaint);

        float sqSize = PopoverLayoutConstants.HistoryCalendarLegendSquareSize;
        float sqRight = offTextX - offTextW - 6f;
        var sqRect = new SKRect(sqRight - sqSize, baselineY - sqSize + 1f, sqRight, baselineY + 1f);
        using var sqPaint = new SKPaint
        {
            Color = SKColor.Parse(palette.TextMuted).WithAlpha(185),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = PopoverLayoutConstants.StrokeThin,
            PathEffect = SKPathEffect.CreateDash([2f, 1.5f], 0f),
            IsAntialias = true
        };
        canvas.DrawRoundRect(sqRect, 1.8f, 1.8f, sqPaint);
    }

    private static void DrawOutageList(
        SKCanvas canvas,
        SKRect bounds,
        float innerLeft,
        float innerRight,
        IReadOnlyList<PowerOutageEvent> outages,
        ThemePalette palette,
        SKFont metricFont,
        SKFont microFont,
        SKPaint textPaint,
        SKPaint mutedPaint)
    {
        if (outages.Count == 0)
        {
            canvas.DrawText(LocalizationConstants.NoOutagesRecordedLabel, innerLeft, bounds.Top + 74f, SKTextAlign.Left, metricFont, textPaint);
            canvas.DrawText(LocalizationConstants.NoOutagesSubtitleLabel, innerLeft, bounds.Top + 94f, SKTextAlign.Left, microFont, mutedPaint);
            return;
        }

        float rowTop = bounds.Top + 54f;
        int count = Math.Min(PopoverLayoutConstants.HistoryMaxOutageRows, outages.Count);
        using var divPaint = new SKPaint
        {
            Color = SKColor.Parse(palette.Border).WithAlpha(PopoverLayoutConstants.DividerAlpha),
            StrokeWidth = PopoverLayoutConstants.StrokeThin
        };

        for (int i = 0; i < count; i++)
        {
            PowerOutageEvent outage = outages[i];
            string dateText = outage.StartedAt.ToLocalTime().ToString("MMM d", CultureInfo.InvariantCulture);
            string durText = outage.DurationSeconds >= 60
                ? string.Create(CultureInfo.InvariantCulture, $"{outage.DurationSeconds / 60}m on battery")
                : string.Create(CultureInfo.InvariantCulture, $"{outage.DurationSeconds}s on battery");
            string contextText = outage.PreEventAvrCount > 0
                ? string.Create(CultureInfo.InvariantCulture, $"{outage.PreEventAvrCount} AVR pre-events")
                : (outage.MinBatteryVoltageDc < PopoverLayoutConstants.HistoryOutageLowVoltageThreshold
                    ? LocalizationConstants.OutageAutoShutdownRiskLabel
                    : LocalizationConstants.OutageGridRestoredLabel);
            string detailLine = string.Create(CultureInfo.InvariantCulture, $"Min {outage.MinBatteryVoltageDc:F2} V · {contextText}");

            SKColor severityColor = outage.DurationSeconds >= PopoverLayoutConstants.HistoryOutageDangerSeconds ||
                                    outage.MinBatteryVoltageDc < PopoverLayoutConstants.HistoryOutageLowVoltageThreshold
                ? SKColor.Parse(palette.Danger)
                : (outage.DurationSeconds >= PopoverLayoutConstants.HistoryOutageWarningSeconds || outage.PreEventAvrCount > 0
                    ? SKColor.Parse(palette.Warning)
                    : SKColor.Parse(palette.Ok));

            using var severityPaint = new SKPaint { Color = severityColor, IsAntialias = true };
            canvas.DrawText($"{dateText} · {durText}", innerLeft, rowTop + 12f, SKTextAlign.Left, metricFont, severityPaint);
            canvas.DrawText(detailLine, innerLeft, rowTop + 29f, SKTextAlign.Left, microFont, mutedPaint);

            if (i < count - 1)
            {
                float dividerY = rowTop + PopoverLayoutConstants.HistoryOutageRowHeight - 6f;
                canvas.DrawLine(innerLeft, dividerY, innerRight, dividerY, divPaint);
            }

            rowTop += PopoverLayoutConstants.HistoryOutageRowHeight;
        }
    }

    private static void DrawPeriodKpis(
        SKCanvas canvas,
        SKRect bounds,
        float innerLeft,
        float innerRight,
        IReadOnlyList<DailyTelemetrySummary> days,
        int windowDays,
        ThemePalette palette,
        SKFont microFont,
        SKFont valueFont,
        SKPaint mutedPaint)
    {
        float dividerY = bounds.Bottom - PopoverLayoutConstants.HistoryKpiFooterHeight;
        using var divPaint = new SKPaint
        {
            Color = SKColor.Parse(palette.Border).WithAlpha(PopoverLayoutConstants.DividerAlpha),
            StrokeWidth = PopoverLayoutConstants.StrokeThin
        };
        canvas.DrawLine(innerLeft, dividerY, innerRight, dividerY, divPaint);

        DateOnly cutoff = DateOnly.FromDateTime(DateTime.Now).AddDays(-(windowDays - 1));
        List<DailyTelemetrySummary> window = days.Where(d => d.Date >= cutoff).ToList();

        double totalKwh = window.Sum(d => d.EnergyKwh);
        int activeDays = window.Count(d => d.EnergyKwh > 0.0);
        double avgKwh = activeDays > 0 ? totalKwh / activeDays : 0.0;
        int totalAvr = window.Sum(d => d.AvrEventCount);
        int totalOutages = window.Sum(d => d.OutageCount);

        float colW = (innerRight - innerLeft) / 4f;
        DrawKpi(canvas, innerLeft, dividerY, LocalizationConstants.TotalKwhKpiLabel, PopoverViewModel.FormatEnergyText(totalKwh), ResolveKwhColor(avgKwh, palette), microFont, valueFont, mutedPaint);
        DrawKpi(canvas, innerLeft + colW, dividerY, LocalizationConstants.AvgPerDayKpiLabel, PopoverViewModel.FormatEnergyText(avgKwh), ResolveKwhColor(avgKwh, palette), microFont, valueFont, mutedPaint);
        DrawKpi(canvas, innerLeft + (colW * 2f), dividerY, LocalizationConstants.AvrFixesKpiLabel, totalAvr.ToString(CultureInfo.InvariantCulture), totalAvr > 0 ? SKColor.Parse(palette.Warning) : SKColor.Parse(palette.Ok), microFont, valueFont, mutedPaint);
        DrawKpi(canvas, innerLeft + (colW * 3f), dividerY, LocalizationConstants.OutagesKpiLabel, totalOutages.ToString(CultureInfo.InvariantCulture), totalOutages >= 3 ? SKColor.Parse(palette.Danger) : (totalOutages > 0 ? SKColor.Parse(palette.Warning) : SKColor.Parse(palette.Ok)), microFont, valueFont, mutedPaint);
    }

    private static void DrawKpi(
        SKCanvas canvas,
        float x,
        float dividerY,
        string label,
        string value,
        SKColor valueColor,
        SKFont microFont,
        SKFont valueFont,
        SKPaint mutedPaint)
    {
        canvas.DrawText(label, x, dividerY + 15f, SKTextAlign.Left, microFont, mutedPaint);
        using var valPaint = new SKPaint { Color = valueColor, IsAntialias = true };
        canvas.DrawText(value, x, dividerY + 32f, SKTextAlign.Left, valueFont, valPaint);
    }

    internal static SKColor ResolveKwhColor(double kwh, ThemePalette palette) => kwh switch
    {
        _ when kwh >= PopoverLayoutConstants.HistoryKwhDangerThreshold => SKColor.Parse(palette.Danger),
        _ when kwh >= PopoverLayoutConstants.HistoryKwhWarningThreshold => SKColor.Parse(palette.Warning),
        _ => SKColor.Parse(palette.Ok)
    };
}
