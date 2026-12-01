using System.Globalization;
using SkiaSharp;
using VoltTray.Core.History;
using VoltTray.UI.Models;
using VoltTray.UI.Tokens;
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
        float titleCenterY = bounds.Top + pad + PopoverLayoutConstants.HistoryTitleCenterOffsetY;
        canvas.DrawText(
            LocalizationConstants.HistorySectionTitle,
            innerLeft,
            titleCenterY - ((sectionMetrics.Ascent + sectionMetrics.Descent) / 2f),
            SKTextAlign.Left,
            sectionFont,
            textPaint);

        var tabContainer = new SKRect(
            layout.HistoryTab5Days.Left - PopoverLayoutConstants.HistoryTabContainerPadX,
            layout.HistoryTab5Days.Top - PopoverLayoutConstants.HistoryTabContainerPadY,
            layout.HistoryTabOutages.Right + PopoverLayoutConstants.HistoryTabContainerPadX,
            layout.HistoryTabOutages.Bottom + PopoverLayoutConstants.HistoryTabContainerPadY);
        using var containerPaint = new SKPaint
        {
            Color = SKColor.Parse(palette.Border).WithAlpha(PopoverLayoutConstants.HistoryTabContainerAlpha),
            IsAntialias = true
        };
        canvas.DrawRoundRect(
            tabContainer,
            PopoverLayoutConstants.HistoryTabContainerRadius,
            PopoverLayoutConstants.HistoryTabContainerRadius,
            containerPaint);

        DrawTabPill(canvas, layout.HistoryTab5Days, LocalizationConstants.HistoryTab5DaysLabel, activeTab == HistoryViewTab.FiveDays, palette, microFont);
        DrawTabPill(canvas, layout.HistoryTabMonth, LocalizationConstants.HistoryTabMonthLabel, activeTab == HistoryViewTab.Month, palette, microFont);
        DrawTabPill(canvas, layout.HistoryTabOutages, LocalizationConstants.HistoryTabOutagesLabel, activeTab == HistoryViewTab.OutageDays, palette, microFont);

        IReadOnlyList<DailyTelemetrySummary> days = history?.RecentDays ?? [];
        IReadOnlyList<PowerOutageEvent> outages = history?.RecentOutages ?? [];

        switch (activeTab)
        {
            case HistoryViewTab.Month:
                DrawMonthCalendar(canvas, bounds, innerLeft, innerRight, days, palette, microFont, mutedPaint);
                DrawPeriodKpis(canvas, bounds, innerLeft, innerRight, days, PopoverLayoutConstants.HistoryMonthWindowDays, palette, microFont, kpiValueFont, mutedPaint);
                break;
            case HistoryViewTab.OutageDays:
                DrawOutageList(canvas, bounds, innerLeft, innerRight, outages, palette, metricFont, microFont, textPaint, mutedPaint);
                break;
            default:
                DrawFiveDayBars(canvas, bounds, innerLeft, innerRight, days, palette, microFont, mutedPaint);
                DrawPeriodKpis(canvas, bounds, innerLeft, innerRight, days, PopoverLayoutConstants.HistoryFiveDayWindowDays, palette, microFont, kpiValueFont, mutedPaint);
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
                Color = SKColor.Parse(palette.Text).WithAlpha(PopoverLayoutConstants.HistoryTabActiveFillAlpha),
                IsAntialias = true
            };
            canvas.DrawRoundRect(
                skRect,
                PopoverLayoutConstants.HistoryTabActiveRadius,
                PopoverLayoutConstants.HistoryTabActiveRadius,
                fillPaint);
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
        float subtitleY = bounds.Top + PopoverLayoutConstants.HistorySubtitleOffsetY;
        canvas.DrawText(LocalizationConstants.DailyEnergyLabel, innerLeft, subtitleY, SKTextAlign.Left, microFont, mutedPaint);
        canvas.DrawText(LocalizationConstants.PcOffLegendLabel, innerRight, subtitleY, SKTextAlign.Right, microFont, mutedPaint);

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

        float plotTop = bounds.Top + PopoverLayoutConstants.HistoryContentTopOffsetY;
        float plotBottom = bounds.Bottom - PopoverLayoutConstants.HistoryKpiFooterHeight - PopoverLayoutConstants.HistoryContentBottomGap;
        var plotBounds = new SKRect(innerLeft, plotTop, innerRight, Math.Max(plotTop + PopoverLayoutConstants.HistoryMinPlotHeight, plotBottom));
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
        float subtitleY = bounds.Top + PopoverLayoutConstants.HistorySubtitleOffsetY;
        canvas.DrawText(LocalizationConstants.MonthlyCalendarLabel, innerLeft, subtitleY, SKTextAlign.Left, microFont, mutedPaint);
        DrawMonthLegend(canvas, innerRight, subtitleY, palette, microFont, mutedPaint);

        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        var firstOfMonth = new DateOnly(today.Year, today.Month, 1);
        int daysInMonth = DateTime.DaysInMonth(today.Year, today.Month);
        int cols = PopoverLayoutConstants.HistoryCalendarCols;
        int startCol = ((int)firstOfMonth.DayOfWeek + (cols - 1)) % cols;
        var byDate = days.ToDictionary(d => d.Date);

        float totalW = innerRight - innerLeft;
        float gap = PopoverLayoutConstants.HistoryCalendarCellGap;
        float cellW = (totalW - (gap * (cols - 1))) / cols;

        float weekdayY = bounds.Top + PopoverLayoutConstants.HistoryWeekdayHeaderOffsetY;
        for (int c = 0; c < cols; c++)
        {
            float colCenterX = innerLeft + (c * (cellW + gap)) + (cellW / 2f);
            canvas.DrawText(WeekdayHeaders[c], colCenterX, weekdayY, SKTextAlign.Center, microFont, mutedPaint);
        }

        int rows = (startCol + daysInMonth + cols - 1) / cols;
        float gridTop = bounds.Top + PopoverLayoutConstants.HistoryCalendarGridTopOffsetY;
        float gridBottom = bounds.Bottom - PopoverLayoutConstants.HistoryKpiFooterHeight - PopoverLayoutConstants.HistoryContentBottomGap;
        float availableH = Math.Max(PopoverLayoutConstants.HistoryCalendarMinGridHeight, gridBottom - gridTop);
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
                    Color = SKColor.Parse(palette.TextMuted).WithAlpha(PopoverLayoutConstants.HistoryCalendarOffFillAlpha),
                    IsAntialias = true
                };
                canvas.DrawRoundRect(cellRect, PopoverLayoutConstants.HistoryCalendarCellRadius, PopoverLayoutConstants.HistoryCalendarCellRadius, offFill);

                using var offStroke = new SKPaint
                {
                    Color = SKColor.Parse(palette.TextMuted).WithAlpha(PopoverLayoutConstants.HistoryCalendarOffStrokeAlpha),
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = PopoverLayoutConstants.StrokeThin,
                    PathEffect = SKPathEffect.CreateDash([PopoverLayoutConstants.HistoryCalendarDashOn, PopoverLayoutConstants.HistoryCalendarDashOff], 0f),
                    IsAntialias = true
                };
                canvas.DrawRoundRect(cellRect, PopoverLayoutConstants.HistoryCalendarCellRadius, PopoverLayoutConstants.HistoryCalendarCellRadius, offStroke);
                canvas.DrawText(dayText, cellRect.MidX, textBaseline, SKTextAlign.Center, microFont, mutedPaint);
            }
            else
            {
                SKColor tone = ResolveKwhColor(summary.EnergyKwh, palette);
                using var fillPaint = new SKPaint { Color = tone.WithAlpha(PopoverLayoutConstants.HistoryCalendarActiveFillAlpha), IsAntialias = true };
                canvas.DrawRoundRect(cellRect, PopoverLayoutConstants.HistoryCalendarCellRadius, PopoverLayoutConstants.HistoryCalendarCellRadius, fillPaint);

                using var borderPaint = new SKPaint
                {
                    Color = tone.WithAlpha(PopoverLayoutConstants.HistoryCalendarActiveStrokeAlpha),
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
                    canvas.DrawCircle(
                        cellRect.Right - PopoverLayoutConstants.HistoryCalendarOutageDotInset,
                        cellRect.Top + PopoverLayoutConstants.HistoryCalendarOutageDotInset,
                        PopoverLayoutConstants.HistoryOutageDotRadius,
                        dotPaint);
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
        float dotX = outageTextX - outageTextW - PopoverLayoutConstants.HistoryLegendIconGap - dotRadius;
        float dotY = baselineY - PopoverLayoutConstants.HistoryLegendDotOffsetY;
        using var dotPaint = new SKPaint { Color = SKColor.Parse(palette.Danger), IsAntialias = true };
        canvas.DrawCircle(dotX, dotY, dotRadius, dotPaint);

        float sepW = microFont.MeasureText(LocalizationConstants.MonthCalendarLegendSeparator);
        float sepX = dotX - dotRadius - PopoverLayoutConstants.HistoryLegendSeparatorGap;
        canvas.DrawText(LocalizationConstants.MonthCalendarLegendSeparator, sepX, baselineY, SKTextAlign.Right, microFont, mutedPaint);

        float offTextW = microFont.MeasureText(LocalizationConstants.MonthCalendarLegendOffLabel);
        float offTextX = sepX - sepW - PopoverLayoutConstants.HistoryLegendSeparatorGap;
        canvas.DrawText(LocalizationConstants.MonthCalendarLegendOffLabel, offTextX, baselineY, SKTextAlign.Right, microFont, mutedPaint);

        float sqSize = PopoverLayoutConstants.HistoryCalendarLegendSquareSize;
        float sqRight = offTextX - offTextW - PopoverLayoutConstants.HistoryLegendIconGap;
        var sqRect = new SKRect(
            sqRight - sqSize,
            baselineY - sqSize + PopoverLayoutConstants.HistoryLegendSquareOffsetY,
            sqRight,
            baselineY + PopoverLayoutConstants.HistoryLegendSquareOffsetY);
        using var sqPaint = new SKPaint
        {
            Color = SKColor.Parse(palette.TextMuted).WithAlpha(PopoverLayoutConstants.HistoryLegendSquareAlpha),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = PopoverLayoutConstants.StrokeThin,
            PathEffect = SKPathEffect.CreateDash([PopoverLayoutConstants.HistoryLegendDashOn, PopoverLayoutConstants.HistoryLegendDashOff], 0f),
            IsAntialias = true
        };
        canvas.DrawRoundRect(sqRect, PopoverLayoutConstants.HistoryLegendSquareRadius, PopoverLayoutConstants.HistoryLegendSquareRadius, sqPaint);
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
            canvas.DrawText(LocalizationConstants.NoOutagesRecordedLabel, innerLeft, bounds.Top + PopoverLayoutConstants.HistoryOutageEmptyTitleOffsetY, SKTextAlign.Left, metricFont, textPaint);
            canvas.DrawText(LocalizationConstants.NoOutagesSubtitleLabel, innerLeft, bounds.Top + PopoverLayoutConstants.HistoryOutageEmptySubtitleOffsetY, SKTextAlign.Left, microFont, mutedPaint);
            return;
        }

        float rowTop = bounds.Top + PopoverLayoutConstants.HistoryContentTopOffsetY;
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
            string durText = outage.DurationSeconds >= PopoverLayoutConstants.SecondsPerMinute
                ? string.Create(CultureInfo.InvariantCulture, $"{outage.DurationSeconds / PopoverLayoutConstants.SecondsPerMinute}m on battery")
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
            canvas.DrawText($"{dateText} · {durText}", innerLeft, rowTop + PopoverLayoutConstants.HistoryOutageTitleOffsetY, SKTextAlign.Left, metricFont, severityPaint);
            canvas.DrawText(detailLine, innerLeft, rowTop + PopoverLayoutConstants.HistoryOutageDetailOffsetY, SKTextAlign.Left, microFont, mutedPaint);

            if (i < count - 1)
            {
                float dividerY = rowTop + PopoverLayoutConstants.HistoryOutageRowHeight - PopoverLayoutConstants.HistoryOutageDividerInsetBottom;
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

        float colW = (innerRight - innerLeft) / PopoverLayoutConstants.HistoryKpiColumns;
        DrawKpi(canvas, innerLeft, dividerY, LocalizationConstants.TotalKwhKpiLabel, PopoverViewModel.FormatEnergyText(totalKwh), ResolveKwhColor(avgKwh, palette), microFont, valueFont, mutedPaint);
        DrawKpi(canvas, innerLeft + colW, dividerY, LocalizationConstants.AvgPerDayKpiLabel, PopoverViewModel.FormatEnergyText(avgKwh), ResolveKwhColor(avgKwh, palette), microFont, valueFont, mutedPaint);
        DrawKpi(canvas, innerLeft + (colW * 2f), dividerY, LocalizationConstants.AvrFixesKpiLabel, totalAvr.ToString(CultureInfo.InvariantCulture), totalAvr > 0 ? SKColor.Parse(palette.Warning) : SKColor.Parse(palette.Ok), microFont, valueFont, mutedPaint);
        DrawKpi(canvas, innerLeft + (colW * 3f), dividerY, LocalizationConstants.OutagesKpiLabel, totalOutages.ToString(CultureInfo.InvariantCulture), totalOutages >= PopoverLayoutConstants.HistoryOutagesDangerCount ? SKColor.Parse(palette.Danger) : (totalOutages > 0 ? SKColor.Parse(palette.Warning) : SKColor.Parse(palette.Ok)), microFont, valueFont, mutedPaint);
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
        canvas.DrawText(label, x, dividerY + PopoverLayoutConstants.HistoryKpiLabelOffsetY, SKTextAlign.Left, microFont, mutedPaint);
        using var valPaint = new SKPaint { Color = valueColor, IsAntialias = true };
        canvas.DrawText(value, x, dividerY + PopoverLayoutConstants.HistoryKpiValueOffsetY, SKTextAlign.Left, valueFont, valPaint);
    }

    internal static SKColor ResolveKwhColor(double kwh, ThemePalette palette) => kwh switch
    {
        _ when kwh >= PopoverLayoutConstants.HistoryKwhDangerThreshold => SKColor.Parse(palette.Danger),
        _ when kwh >= PopoverLayoutConstants.HistoryKwhWarningThreshold => SKColor.Parse(palette.Warning),
        _ => SKColor.Parse(palette.Ok)
    };
}
