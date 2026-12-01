using System.Globalization;
using VoltTray.Core.History;
using VoltTray.UI.Models;
using VoltTray.UI.Tokens;

namespace VoltTray.UI.Popover;

/// <summary>
/// Builds interactive hover tooltip hit-zones matching the VoltTray UI Studio mockup.
/// </summary>
internal static class PopoverTooltipLayout
{
    public static IReadOnlyList<PopoverTooltipHitZone> BuildZones(
        int width,
        int height,
        HistoryViewTab activeTab,
        TelemetryHistorySnapshot? history,
        DateOnly today)
    {
        var zones = new List<PopoverTooltipHitZone>(48);
        int contentWidth = width - (PopoverLayoutConstants.OuterMargin * 2);
        int subCardWidth = (contentWidth - PopoverLayoutConstants.ColumnGap) / 2;
        int subCardTop = PopoverLayoutConstants.OuterMargin + PopoverLayoutConstants.HeaderHeight + PopoverLayoutConstants.SectionGap;
        int leftCardLeft = PopoverLayoutConstants.OuterMargin;
        int leftCardRight = leftCardLeft + subCardWidth;
        int rightCardLeft = leftCardRight + PopoverLayoutConstants.ColumnGap;
        int rightCardRight = PopoverLayoutConstants.OuterMargin + contentWidth;

        // Left card (Grid & Inverter): AC Range, Events
        zones.Add(new PopoverTooltipHitZone(new ViewRect(leftCardLeft + 10, subCardTop + 136, leftCardRight - 10, subCardTop + 156), LocalizationConstants.TipAcRange));
        zones.Add(new PopoverTooltipHitZone(new ViewRect(leftCardLeft + 10, subCardTop + 156, leftCardRight - 10, subCardTop + 178), LocalizationConstants.TipEvents));

        // Right card (Battery): PEUKERT RUNTIME, Stage, Health · Rint
        zones.Add(new PopoverTooltipHitZone(new ViewRect(rightCardLeft + 10, subCardTop + 34, rightCardRight - 10, subCardTop + 60), LocalizationConstants.TipPeukertRuntime));
        zones.Add(new PopoverTooltipHitZone(new ViewRect(rightCardLeft + 10, subCardTop + 96, rightCardRight - 10, subCardTop + 116), LocalizationConstants.TipStage));
        zones.Add(new PopoverTooltipHitZone(new ViewRect(rightCardLeft + 10, subCardTop + 156, rightCardRight - 10, subCardTop + 178), LocalizationConstants.TipHealthRint));

        // Active Load band: FREE, SESSION MAX, TODAY
        int loadBandTop = subCardTop + PopoverLayoutConstants.SubCardHeight + PopoverLayoutConstants.SectionGap;
        int loadInnerLeft = PopoverLayoutConstants.OuterMargin + PopoverLayoutConstants.LoadBandPadding;
        int loadInnerWidth = contentWidth - (PopoverLayoutConstants.LoadBandPadding * 2);
        int loadColWidth = loadInnerWidth / 3;
        int loadKpiTop = loadBandTop + 56;
        int loadKpiBottom = loadBandTop + PopoverLayoutConstants.LoadBandHeight - 4;
        zones.Add(new PopoverTooltipHitZone(new ViewRect(loadInnerLeft, loadKpiTop, loadInnerLeft + loadColWidth, loadKpiBottom), LocalizationConstants.TipFree));
        zones.Add(new PopoverTooltipHitZone(new ViewRect(loadInnerLeft + loadColWidth, loadKpiTop, loadInnerLeft + (loadColWidth * 2), loadKpiBottom), LocalizationConstants.TipSessionMax));
        zones.Add(new PopoverTooltipHitZone(new ViewRect(loadInnerLeft + (loadColWidth * 2), loadKpiTop, loadInnerLeft + loadInnerWidth, loadKpiBottom), LocalizationConstants.TipToday));

        // History card
        int historyTop = loadBandTop + PopoverLayoutConstants.LoadBandHeight + PopoverLayoutConstants.SectionGap;
        int historyBottom = historyTop + PopoverLayoutConstants.HistoryCardHeight;
        int histInnerLeft = PopoverLayoutConstants.OuterMargin + PopoverLayoutConstants.HistoryCardPadding;
        int histInnerRight = PopoverLayoutConstants.OuterMargin + contentWidth - PopoverLayoutConstants.HistoryCardPadding;
        int histInnerWidth = histInnerRight - histInnerLeft;

        IReadOnlyList<DailyTelemetrySummary> days = history?.RecentDays ?? [];
        var byDate = days.ToDictionary(d => d.Date);

        if (activeTab == HistoryViewTab.FiveDays)
        {
            zones.Add(new PopoverTooltipHitZone(new ViewRect(histInnerLeft, historyTop + 34, histInnerLeft + 140, historyTop + 52), LocalizationConstants.TipDailyEnergy));

            int slotCount = PopoverLayoutConstants.HistoryFiveDaySlots;
            int plotTop = historyTop + (int)PopoverLayoutConstants.HistoryContentTopOffsetY;
            int plotBottom = historyBottom - (int)PopoverLayoutConstants.HistoryKpiFooterHeight - (int)PopoverLayoutConstants.HistoryContentBottomGap;
            double colW = histInnerWidth / (double)slotCount;

            for (int i = 0; i < slotCount; i++)
            {
                DateOnly date = today.AddDays(-(slotCount - 1 - i));
                byDate.TryGetValue(date, out DailyTelemetrySummary? summary);
                string label = i == slotCount - 1
                    ? LocalizationConstants.TodayShortLabel
                    : date.ToString("ddd", CultureInfo.InvariantCulture);

                string tipText = summary is null || summary.EnergyKwh <= 0.0
                    ? string.Create(CultureInfo.InvariantCulture, $"{label}: PC was off (no usage recorded)")
                    : string.Create(CultureInfo.InvariantCulture, $"{label}: {PopoverViewModel.FormatEnergyText(summary.EnergyKwh)} · Peak {summary.PeakWatts} W");

                int colLeft = (int)Math.Round(histInnerLeft + (colW * i));
                int colRight = (int)Math.Round(histInnerLeft + (colW * (i + 1)));
                zones.Add(new PopoverTooltipHitZone(new ViewRect(colLeft, plotTop, colRight, plotBottom), tipText));
            }
        }
        else if (activeTab == HistoryViewTab.Month)
        {
            zones.Add(new PopoverTooltipHitZone(new ViewRect(histInnerLeft, historyTop + 34, histInnerLeft + 165, historyTop + 52), LocalizationConstants.TipMonthlyCalendar));

            var firstOfMonth = new DateOnly(today.Year, today.Month, 1);
            int daysInMonth = DateTime.DaysInMonth(today.Year, today.Month);
            int cols = PopoverLayoutConstants.HistoryCalendarCols;
            int startCol = ((int)firstOfMonth.DayOfWeek + (cols - 1)) % cols;
            float gap = PopoverLayoutConstants.HistoryCalendarCellGap;
            float cellW = (histInnerWidth - (gap * (cols - 1))) / cols;
            int rows = (startCol + daysInMonth + cols - 1) / cols;
            float gridTop = historyTop + PopoverLayoutConstants.HistoryCalendarGridTopOffsetY;
            float gridBottom = historyBottom - PopoverLayoutConstants.HistoryKpiFooterHeight - PopoverLayoutConstants.HistoryContentBottomGap;
            float availableH = Math.Max(PopoverLayoutConstants.HistoryCalendarMinGridHeight, gridBottom - gridTop);
            float cellH = Math.Min(PopoverLayoutConstants.HistoryCalendarCellHeight, (availableH - (gap * Math.Max(0, rows - 1))) / Math.Max(1, rows));

            for (int day = 1; day <= daysInMonth; day++)
            {
                int slotIndex = startCol + (day - 1);
                int row = slotIndex / cols;
                int col = slotIndex % cols;
                int left = (int)Math.Round(histInnerLeft + (col * (cellW + gap)));
                int top = (int)Math.Round(gridTop + (row * (cellH + gap)));
                var cellRect = new ViewRect(left, top, (int)Math.Round(left + cellW), (int)Math.Round(top + cellH));

                var date = new DateOnly(today.Year, today.Month, day);
                string tipText;
                if (!byDate.TryGetValue(date, out DailyTelemetrySummary? summary) || summary.EnergyKwh <= 0.0)
                {
                    tipText = string.Create(CultureInfo.InvariantCulture, $"Day {day}: PC off · No data");
                }
                else if (summary.OutageCount > 0)
                {
                    tipText = string.Create(CultureInfo.InvariantCulture, $"Day {day}: {PopoverViewModel.FormatEnergyText(summary.EnergyKwh)} · {summary.OutageCount} outage(s)");
                }
                else
                {
                    tipText = string.Create(CultureInfo.InvariantCulture, $"Day {day}: {PopoverViewModel.FormatEnergyText(summary.EnergyKwh)}");
                }

                zones.Add(new PopoverTooltipHitZone(cellRect, tipText));
            }
        }

        if (activeTab is HistoryViewTab.FiveDays or HistoryViewTab.Month)
        {
            int kpiTop = historyBottom - (int)PopoverLayoutConstants.HistoryKpiFooterHeight;
            int kpiBottom = historyBottom - 2;
            int kpiColW = histInnerWidth / (int)PopoverLayoutConstants.HistoryKpiColumns;
            zones.Add(new PopoverTooltipHitZone(new ViewRect(histInnerLeft, kpiTop, histInnerLeft + kpiColW, kpiBottom), LocalizationConstants.TipTotalKwh));
            zones.Add(new PopoverTooltipHitZone(new ViewRect(histInnerLeft + kpiColW, kpiTop, histInnerLeft + (kpiColW * 2), kpiBottom), LocalizationConstants.TipAvgPerDay));
            zones.Add(new PopoverTooltipHitZone(new ViewRect(histInnerLeft + (kpiColW * 2), kpiTop, histInnerLeft + (kpiColW * 3), kpiBottom), LocalizationConstants.TipAvrFixes));
            zones.Add(new PopoverTooltipHitZone(new ViewRect(histInnerLeft + (kpiColW * 3), kpiTop, histInnerRight, kpiBottom), LocalizationConstants.TipOutages));
        }

        return zones;
    }

    public static PopoverTooltipHitZone? FindTooltip(IReadOnlyList<PopoverTooltipHitZone> zones, int x, int y)
    {
        for (int i = 0; i < zones.Count; i++)
        {
            if (PopoverHitTestLayout.Contains(zones[i].Bounds, x, y))
            {
                return zones[i];
            }
        }

        return null;
    }
}
