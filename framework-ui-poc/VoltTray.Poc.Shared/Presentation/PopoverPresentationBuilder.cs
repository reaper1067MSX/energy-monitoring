using System.Globalization;
using VoltTray.Poc.Shared.Telemetry;
using VoltTray.Poc.Shared.Tokens;

namespace VoltTray.Poc.Shared.Presentation;

public static class PopoverPresentationBuilder
{
    public static PopoverLayoutState Build(
        UpsTelemetrySnapshot telemetry,
        TelemetryHistorySnapshot history,
        HistoryViewTab activeTab,
        PocThemeMode themeMode,
        DateOnly? todayOverride = null)
    {
        ArgumentNullException.ThrowIfNull(telemetry);
        ArgumentNullException.ThrowIfNull(history);

        PocThemePalette palette = PocThemePalette.ForMode(themeMode);
        DateOnly today = todayOverride ?? DateOnly.FromDateTime(telemetry.Timestamp.LocalDateTime);

        PopoverHeaderState header = BuildHeader(telemetry, palette);
        PopoverGridState grid = BuildGrid(telemetry, history);
        PopoverBatteryState battery = BuildBattery(telemetry);
        PopoverLoadState load = BuildLoad(telemetry, history);

        Dictionary<DateOnly, DailyTelemetrySummary> byDate = history.RecentDays.ToDictionary(d => d.Date);
        IReadOnlyList<FiveDayBarSlotState> fiveDayBars = BuildFiveDayBars(today, byDate);
        (IReadOnlyList<MonthCalendarCellState> monthCells, int monthRows) = BuildMonthCells(today, byDate);
        IReadOnlyList<OutageRowState> outageRows = BuildOutageRows(history.RecentOutages);

        HistoryPeriodKpiState? periodKpis = activeTab switch
        {
            HistoryViewTab.FiveDays => BuildPeriodKpis(today, history.RecentDays, PocLayoutTokens.HistoryFiveDayWindowDays),
            HistoryViewTab.Month => BuildPeriodKpis(today, history.RecentDays, PocLayoutTokens.HistoryMonthWindowDays),
            _ => null
        };

        var actionDock = new PopoverActionDockState(
            SelfTestButtonLabel: telemetry.IsTestInProgress ? PocCopyTokens.BatteryTestRunningLabel : PocCopyTokens.BatteryTestLabel,
            BeeperButtonLabel: telemetry.IsBeeperMuted ? PocCopyTokens.UnmuteAlarmLabel : PocCopyTokens.MuteAlarmLabel,
            IsTestInProgress: telemetry.IsTestInProgress,
            IsBeeperMuted: telemetry.IsBeeperMuted);

        return new PopoverLayoutState(
            ThemeMode: themeMode,
            Palette: palette,
            ActiveTab: activeTab,
            Header: header,
            Grid: grid,
            Battery: battery,
            Load: load,
            FiveDayBars: fiveDayBars,
            MonthCells: monthCells,
            MonthRows: monthRows,
            OutageRows: outageRows,
            PeriodKpis: periodKpis,
            ActionDock: actionDock,
            TrayTooltipText: FormatTrayTooltip(telemetry));
    }

    public static string FormatEnergyText(double energyKwh)
    {
        double clamped = Math.Max(0.0, energyKwh);
        if (clamped < 1.0)
        {
            int wattHours = (int)Math.Round(clamped * PocLayoutTokens.WattHoursPerKwh, MidpointRounding.AwayFromZero);
            return string.Create(CultureInfo.InvariantCulture, $"{wattHours} Wh");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{clamped:F1} kWh");
    }

    public static string FormatBarEnergyText(double energyKwh)
    {
        double clamped = Math.Max(0.0, energyKwh);
        if (clamped < 1.0)
        {
            int wattHours = (int)Math.Round(clamped * PocLayoutTokens.WattHoursPerKwh, MidpointRounding.AwayFromZero);
            return string.Create(CultureInfo.InvariantCulture, $"{wattHours}w");
        }

        return clamped.ToString("0.0", CultureInfo.InvariantCulture);
    }

    public static string FormatRuntimeText(int? minutes) =>
        minutes is int value
            ? string.Create(CultureInfo.InvariantCulture, $"≈ {value} min")
            : PocCopyTokens.UnavailablePlaceholder;

    public static string FormatTrayTooltip(UpsTelemetrySnapshot telemetry)
    {
        ArgumentNullException.ThrowIfNull(telemetry);

        string title = string.IsNullOrWhiteSpace(telemetry.ModelName)
            ? PocCopyTokens.AppTitle
            : telemetry.ModelName.Trim();

        string? runtimeSegment = telemetry.EstimatedRuntimeMinutes is int mins
            ? FormatRuntimeText(mins)
            : null;
        string metricsSegment = runtimeSegment is null
            ? string.Create(CultureInfo.InvariantCulture, $"{telemetry.BatteryPercentage}%")
            : string.Create(CultureInfo.InvariantCulture, $"{telemetry.BatteryPercentage}% · {runtimeSegment}");

        return telemetry.State switch
        {
            UpsOperationalState.LineNormal => string.Create(CultureInfo.InvariantCulture, $"{title} · Online ({metricsSegment})"),
            UpsOperationalState.OnBattery => string.Create(CultureInfo.InvariantCulture, $"{title} · On Battery ({metricsSegment})"),
            UpsOperationalState.BatteryLow => string.Create(CultureInfo.InvariantCulture, $"{title} · Battery Low ({metricsSegment})"),
            UpsOperationalState.ChargingAvr => string.Create(CultureInfo.InvariantCulture, $"{title} · AVR Boost ({metricsSegment})"),
            UpsOperationalState.Fault => string.Create(CultureInfo.InvariantCulture, $"{title} · Fault (Check Unit)"),
            UpsOperationalState.Paused => string.Create(CultureInfo.InvariantCulture, $"{title} · Monitoring Paused"),
            _ => string.Create(CultureInfo.InvariantCulture, $"{title} · No Communication")
        };
    }

    public static MetricSeverity ResolveKwhSeverity(double energyKwh)
    {
        if (energyKwh >= PocLayoutTokens.HistoryKwhDangerThreshold)
        {
            return MetricSeverity.Critical;
        }

        if (energyKwh >= PocLayoutTokens.HistoryKwhWarningThreshold)
        {
            return MetricSeverity.Medium;
        }

        return MetricSeverity.Nominal;
    }

    private static PopoverHeaderState BuildHeader(UpsTelemetrySnapshot telemetry, PocThemePalette palette)
    {
        string title = string.IsNullOrWhiteSpace(telemetry.ModelName)
            ? PocCopyTokens.AppTitle
            : telemetry.ModelName.Trim();

        string emblem = DeriveEmblem(title);
        string bankSubtitle = string.Create(
            CultureInfo.InvariantCulture,
            $"{telemetry.SeriesBatteryCount}× 12V · {telemetry.NominalBatteryVoltageDc:0}V · {telemetry.RatedCapacityAh:0.#}Ah");

        string statusLabel = telemetry.State switch
        {
            UpsOperationalState.LineNormal => PocCopyTokens.StatusOnline,
            UpsOperationalState.OnBattery or UpsOperationalState.BatteryLow => PocCopyTokens.StatusOnBattery,
            UpsOperationalState.ChargingAvr => PocCopyTokens.StatusAvr,
            UpsOperationalState.Fault => PocCopyTokens.StatusFault,
            UpsOperationalState.Paused => PocCopyTokens.StatusPaused,
            _ => PocCopyTokens.StatusNoComm
        };

        (string chipBg, string chipFg) = palette.ResolveStatusChipColors(telemetry.State);
        return new PopoverHeaderState(title, emblem, bankSubtitle, statusLabel, telemetry.State, chipBg, chipFg);
    }

    private static PopoverGridState BuildGrid(UpsTelemetrySnapshot telemetry, TelemetryHistorySnapshot history)
    {
        bool hasDistinctFaultRef = telemetry.FaultReferenceVoltageAc.HasValue &&
            Math.Abs(telemetry.FaultReferenceVoltageAc.Value - telemetry.InputVoltageAc) >= PocLayoutTokens.DistinctFaultRefDeltaVolts;

        string? faultRefText = hasDistinctFaultRef
            ? string.Create(CultureInfo.InvariantCulture, $"{telemetry.FaultReferenceVoltageAc!.Value:F1} V")
            : null;
        string? temperatureText = telemetry.TemperatureCelsius.HasValue
            ? string.Create(CultureInfo.InvariantCulture, $"{telemetry.TemperatureCelsius.Value:F1} °C")
            : null;

        string regulationMode = telemetry.State switch
        {
            UpsOperationalState.ChargingAvr => PocCopyTokens.ModeAvr,
            UpsOperationalState.LineNormal or UpsOperationalState.Paused => PocCopyTokens.ModeLineInteractive,
            UpsOperationalState.OnBattery or UpsOperationalState.BatteryLow => PocCopyTokens.ModeInverter,
            _ => PocCopyTokens.UnavailablePlaceholder
        };

        string acRangeText = history.TodayMinInputAc is double minAc && history.TodayMaxInputAc is double maxAc
            ? string.Create(CultureInfo.InvariantCulture, $"{minAc:0}–{maxAc:0}V")
            : string.Create(CultureInfo.InvariantCulture, $"{telemetry.InputVoltageAc:0}V");

        string eventsText = string.Create(CultureInfo.InvariantCulture, $"{history.TodayAvrCount} AVR · {history.TodayOutageCount} Out");
        MetricSeverity eventsSeverity = history.TodayOutageCount >= PocLayoutTokens.HistoryOutagesDangerCount
            ? MetricSeverity.Critical
            : (history.TodayOutageCount > 0 || history.TodayAvrCount > 0 ? MetricSeverity.Medium : MetricSeverity.Nominal);

        return new PopoverGridState(
            InputVoltageText: string.Create(CultureInfo.InvariantCulture, $"{telemetry.InputVoltageAc:F1} V AC"),
            OutputVoltageText: string.Create(CultureInfo.InvariantCulture, $"{telemetry.OutputVoltageAc:F1} V"),
            FrequencyText: string.Create(CultureInfo.InvariantCulture, $"{telemetry.FrequencyHz:F1} Hz"),
            RegulationModeText: regulationMode,
            AcRangeText: acRangeText,
            EventsText: eventsText,
            EventsSeverity: eventsSeverity,
            FaultReferenceText: faultRefText,
            TemperatureText: temperatureText);
    }

    private static PopoverBatteryState BuildBattery(UpsTelemetrySnapshot telemetry)
    {
        bool isDischarging = telemetry.State is UpsOperationalState.OnBattery or UpsOperationalState.BatteryLow;
        double perBatteryV = telemetry.SeriesBatteryCount > 0
            ? telemetry.BatteryVoltageDc / telemetry.SeriesBatteryCount
            : telemetry.BatteryVoltageDc;

        string chargeStageText = isDischarging
            ? PocCopyTokens.StageDischargingLabel
            : (perBatteryV >= PocLayoutTokens.FloatVoltagePerBatteryThreshold
                ? PocCopyTokens.StageFloatLabel
                : PocCopyTokens.StageChargingLabel);

        MetricSeverity chargeStageSeverity = isDischarging ? MetricSeverity.Medium : MetricSeverity.Nominal;
        int bankWh = (int)Math.Round(telemetry.NominalBatteryVoltageDc * telemetry.RatedCapacityAh, MidpointRounding.AwayFromZero);

        return new PopoverBatteryState(
            BatteryVoltageText: string.Create(CultureInfo.InvariantCulture, $"{telemetry.BatteryVoltageDc:F2} V"),
            BatteryPercentageText: string.Create(CultureInfo.InvariantCulture, $"{telemetry.BatteryPercentage}%"),
            BatteryPercentage: telemetry.BatteryPercentage,
            RuntimeText: FormatRuntimeText(telemetry.EstimatedRuntimeMinutes),
            ChargeStageText: chargeStageText,
            ChargeStageSeverity: chargeStageSeverity,
            Cell1Text: string.Create(CultureInfo.InvariantCulture, $"{telemetry.Cell1VoltageDc:F2} V"),
            Cell2Text: string.Create(CultureInfo.InvariantCulture, $"{telemetry.Cell2VoltageDc:F2} V"),
            CellsSummaryText: string.Create(
                CultureInfo.InvariantCulture,
                $"{PocCopyTokens.Cell1Label} {telemetry.Cell1VoltageDc:F2}V · {PocCopyTokens.Cell2Label} {telemetry.Cell2VoltageDc:F2}V"),
            BankEnergyWhText: string.Create(CultureInfo.InvariantCulture, $"{bankWh} Wh"));
    }

    private static PopoverLoadState BuildLoad(UpsTelemetrySnapshot telemetry, TelemetryHistorySnapshot history)
    {
        int clampedPct = Math.Clamp(telemetry.LoadPercentage, 0, (int)PocLayoutTokens.PercentageScale);
        int ratedCeiling = telemetry.RatedWatts > 0
            ? telemetry.RatedWatts
            : (clampedPct > 0
                ? (int)(Math.Round((telemetry.ActiveLoadWatts * PocLayoutTokens.PercentageScale / clampedPct) / PocLayoutTokens.RatedRoundingStepWatts) * PocLayoutTokens.RatedRoundingStepWatts)
                : 0);

        MetricSeverity loadSeverity = clampedPct >= PocLayoutTokens.LoadDangerThreshold
            ? MetricSeverity.Critical
            : (clampedPct >= PocLayoutTokens.LoadWarningThreshold ? MetricSeverity.Medium : MetricSeverity.Nominal);

        int freeWatts = Math.Max(0, ratedCeiling - telemetry.ActiveLoadWatts);
        MetricSeverity freeWattsSeverity = freeWatts <= PocLayoutTokens.FreeWattsCriticalThreshold
            ? MetricSeverity.Critical
            : (freeWatts <= PocLayoutTokens.FreeWattsMediumThreshold ? MetricSeverity.Medium : MetricSeverity.Nominal);

        int sessionMaxWatts = Math.Max(telemetry.ActiveLoadWatts, history.SessionPeakWatts);
        MetricSeverity sessionMaxSeverity = sessionMaxWatts >= PocLayoutTokens.SessionMaxCriticalThreshold
            ? MetricSeverity.Critical
            : (sessionMaxWatts >= PocLayoutTokens.SessionMaxMediumThreshold ? MetricSeverity.Medium : MetricSeverity.Nominal);

        double todayKwh = history.TodayEnergyKwh;
        MetricSeverity todaySeverity = ResolveKwhSeverity(todayKwh);

        return new PopoverLoadState(
            LoadPercentage: clampedPct,
            LoadPercentageText: string.Create(CultureInfo.InvariantCulture, $"{clampedPct}%"),
            ActiveLoadWattsText: string.Create(CultureInfo.InvariantCulture, $"{telemetry.ActiveLoadWatts} W"),
            ActiveLoadCeilingText: string.Create(CultureInfo.InvariantCulture, $"({telemetry.ActiveLoadWatts} W {PocCopyTokens.LoadOfSeparator} {ratedCeiling}W)"),
            LoadSeverity: loadSeverity,
            FreeWattsText: string.Create(CultureInfo.InvariantCulture, $"{freeWatts} W"),
            FreeWattsSeverity: freeWattsSeverity,
            SessionMaxWattsText: string.Create(CultureInfo.InvariantCulture, $"{sessionMaxWatts} W"),
            SessionMaxSeverity: sessionMaxSeverity,
            TodayUsageText: FormatEnergyText(todayKwh),
            TodayUsageSeverity: todaySeverity);
    }

    private static IReadOnlyList<FiveDayBarSlotState> BuildFiveDayBars(
        DateOnly today,
        Dictionary<DateOnly, DailyTelemetrySummary> byDate)
    {
        int slotCount = PocLayoutTokens.HistoryFiveDaySlots;
        var slots = new List<FiveDayBarSlotState>(slotCount);

        for (int i = 0; i < slotCount; i++)
        {
            DateOnly date = today.AddDays(-(slotCount - 1 - i));
            byDate.TryGetValue(date, out DailyTelemetrySummary? summary);
            string dayLabel = i == slotCount - 1
                ? PocCopyTokens.TodayShortLabel
                : date.ToString("ddd", CultureInfo.InvariantCulture);

            bool isPcOff = summary is null || summary.EnergyKwh <= 0.0;
            double energyKwh = isPcOff ? 0.0 : summary!.EnergyKwh;
            int peakWatts = isPcOff ? 0 : summary!.PeakWatts;
            MetricSeverity severity = isPcOff ? MetricSeverity.Nominal : ResolveKwhSeverity(energyKwh);
            string valueLabel = isPcOff ? PocCopyTokens.PcOffDashSymbol : FormatBarEnergyText(energyKwh);
            string tooltipText = isPcOff
                ? string.Create(CultureInfo.InvariantCulture, $"{dayLabel}: PC was off (no usage recorded)")
                : string.Create(CultureInfo.InvariantCulture, $"{dayLabel}: {FormatEnergyText(energyKwh)} · Peak {peakWatts} W");

            slots.Add(new FiveDayBarSlotState(
                Index: i,
                Date: date,
                DayLabel: dayLabel,
                EnergyKwh: energyKwh,
                PeakWatts: peakWatts,
                IsPcOff: isPcOff,
                Severity: severity,
                ValueLabel: valueLabel,
                TooltipText: tooltipText));
        }

        return slots;
    }

    private static (IReadOnlyList<MonthCalendarCellState> Cells, int Rows) BuildMonthCells(
        DateOnly today,
        Dictionary<DateOnly, DailyTelemetrySummary> byDate)
    {
        var firstOfMonth = new DateOnly(today.Year, today.Month, 1);
        int daysInMonth = DateTime.DaysInMonth(today.Year, today.Month);
        int cols = PocLayoutTokens.HistoryCalendarCols;
        int startCol = ((int)firstOfMonth.DayOfWeek + (cols - 1)) % cols;
        int rows = (startCol + daysInMonth + cols - 1) / cols;

        var cells = new List<MonthCalendarCellState>(daysInMonth);
        for (int day = 1; day <= daysInMonth; day++)
        {
            int slotIndex = startCol + (day - 1);
            int row = slotIndex / cols;
            int col = slotIndex % cols;
            var date = new DateOnly(today.Year, today.Month, day);

            if (!byDate.TryGetValue(date, out DailyTelemetrySummary? summary) || summary.EnergyKwh <= 0.0)
            {
                cells.Add(new MonthCalendarCellState(
                    Day: day,
                    Date: date,
                    Row: row,
                    Column: col,
                    IsCurrentMonth: true,
                    IsPcOff: true,
                    EnergyKwh: 0.0,
                    OutageCount: 0,
                    Severity: MetricSeverity.Nominal,
                    TooltipText: string.Create(CultureInfo.InvariantCulture, $"Day {day}: PC off · No data")));
            }
            else
            {
                string tooltip = summary.OutageCount > 0
                    ? string.Create(CultureInfo.InvariantCulture, $"Day {day}: {FormatEnergyText(summary.EnergyKwh)} · {summary.OutageCount} outage(s)")
                    : string.Create(CultureInfo.InvariantCulture, $"Day {day}: {FormatEnergyText(summary.EnergyKwh)}");

                cells.Add(new MonthCalendarCellState(
                    Day: day,
                    Date: date,
                    Row: row,
                    Column: col,
                    IsCurrentMonth: true,
                    IsPcOff: false,
                    EnergyKwh: summary.EnergyKwh,
                    OutageCount: summary.OutageCount,
                    Severity: ResolveKwhSeverity(summary.EnergyKwh),
                    TooltipText: tooltip));
            }
        }

        return (cells, rows);
    }

    private static IReadOnlyList<OutageRowState> BuildOutageRows(IReadOnlyList<PowerOutageEvent> outages)
    {
        int count = Math.Min(PocLayoutTokens.HistoryMaxOutageRows, outages.Count);
        var rows = new List<OutageRowState>(count);

        for (int i = 0; i < count; i++)
        {
            PowerOutageEvent outage = outages[i];
            string dateText = outage.StartedAt.ToLocalTime().ToString("MMM d", CultureInfo.InvariantCulture);
            string durText = outage.DurationSeconds >= PocLayoutTokens.SecondsPerMinute
                ? string.Create(CultureInfo.InvariantCulture, $"{outage.DurationSeconds / PocLayoutTokens.SecondsPerMinute}m on battery")
                : string.Create(CultureInfo.InvariantCulture, $"{outage.DurationSeconds}s on battery");
            string contextText = outage.PreEventAvrCount > 0
                ? string.Create(CultureInfo.InvariantCulture, $"{outage.PreEventAvrCount} AVR pre-events")
                : (outage.MinBatteryVoltageDc < PocLayoutTokens.HistoryOutageLowVoltageThreshold
                    ? PocCopyTokens.OutageAutoShutdownRiskLabel
                    : PocCopyTokens.OutageGridRestoredLabel);

            MetricSeverity severity = outage.DurationSeconds >= PocLayoutTokens.HistoryOutageDangerSeconds ||
                                      outage.MinBatteryVoltageDc < PocLayoutTokens.HistoryOutageLowVoltageThreshold
                ? MetricSeverity.Critical
                : (outage.DurationSeconds >= PocLayoutTokens.HistoryOutageWarningSeconds || outage.PreEventAvrCount > 0
                    ? MetricSeverity.Medium
                    : MetricSeverity.Nominal);

            rows.Add(new OutageRowState(
                TitleText: string.Create(CultureInfo.InvariantCulture, $"{dateText} · {durText}"),
                DetailText: string.Create(CultureInfo.InvariantCulture, $"Min {outage.MinBatteryVoltageDc:F2} V · {contextText}"),
                Severity: severity));
        }

        return rows;
    }

    private static HistoryPeriodKpiState BuildPeriodKpis(
        DateOnly today,
        IReadOnlyList<DailyTelemetrySummary> days,
        int windowDays)
    {
        DateOnly cutoff = today.AddDays(-(windowDays - 1));
        List<DailyTelemetrySummary> window = days.Where(d => d.Date >= cutoff && d.Date <= today).ToList();

        double totalKwh = window.Sum(d => d.EnergyKwh);
        int activeDays = window.Count(d => d.EnergyKwh > 0.0);
        double avgKwh = activeDays > 0 ? totalKwh / activeDays : 0.0;
        int totalAvr = window.Sum(d => d.AvrEventCount);
        int totalOutages = window.Sum(d => d.OutageCount);

        MetricSeverity avgSeverity = ResolveKwhSeverity(avgKwh);
        MetricSeverity avrSeverity = totalAvr > 0 ? MetricSeverity.Medium : MetricSeverity.Nominal;
        MetricSeverity outageSeverity = totalOutages >= PocLayoutTokens.HistoryOutagesDangerCount
            ? MetricSeverity.Critical
            : (totalOutages > 0 ? MetricSeverity.Medium : MetricSeverity.Nominal);

        return new HistoryPeriodKpiState(
            TotalKwhText: FormatEnergyText(totalKwh),
            TotalKwhSeverity: avgSeverity,
            AvgPerDayText: FormatEnergyText(avgKwh),
            AvgPerDaySeverity: avgSeverity,
            AvrFixesText: totalAvr.ToString(CultureInfo.InvariantCulture),
            AvrFixesSeverity: avrSeverity,
            OutagesText: totalOutages.ToString(CultureInfo.InvariantCulture),
            OutagesSeverity: outageSeverity);
    }

    private static string DeriveEmblem(string title)
    {
        string[] words = title.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length >= 2)
        {
            return string.Concat(char.ToUpperInvariant(words[0][0]), char.ToUpperInvariant(words[1][0]));
        }

        return title.Length >= 2
            ? title[..2].ToUpperInvariant()
            : title.ToUpperInvariant();
    }
}
