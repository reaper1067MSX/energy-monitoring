namespace VoltTray.Poc.Shared.Tokens;

public static class PocCopyTokens
{
    public const string AppTitle = "VoltTray";
    public const string UnavailablePlaceholder = "--";

    public const string StatusOnline = "Online";
    public const string StatusOnBattery = "On battery";
    public const string StatusAvr = "AVR Active";
    public const string StatusFault = "UPS Fault";
    public const string StatusNoComm = "No communication";
    public const string StatusPaused = "Paused";

    public const string GridSectionTitle = "Grid & Inverter";
    public const string BatterySectionTitle = "Battery";
    public const string ActiveLoadSectionTitle = "Active Load";
    public const string HistorySectionTitle = "Energy & Grid History";

    public const string InputAcMicroLabel = "INPUT AC";
    public const string OutputLabel = "Output";
    public const string ModeLabel = "Mode";
    public const string ModeLineInteractive = "Line-Int";
    public const string ModeAvr = "AVR Boost";
    public const string ModeInverter = "Inverter";
    public const string AcRangeLabel = "AC Range";
    public const string EventsLabel = "Events";

    public const string RuntimeMicroLabel = "PEUKERT RUNTIME";
    public const string CapacityLabel = "Capacity";
    public const string StageLabel = "Stage";
    public const string StageFloatLabel = "Float";
    public const string StageChargingLabel = "Charging";
    public const string StageDischargingLabel = "Discharging";
    public const string Cell1Label = "Bat 1";
    public const string Cell2Label = "Bat 2";

    public const string LoadCapacitySuffix = "load";
    public const string LoadOfSeparator = "of";
    public const string FreeKpiLabel = "FREE";
    public const string SessionMaxKpiLabel = "SESSION MAX";
    public const string TodayKpiLabel = "TODAY";

    public const string HistoryTab5DaysLabel = "5 Days";
    public const string HistoryTabMonthLabel = "Month";
    public const string HistoryTabOutagesLabel = "Outage Days";
    public const string DailyEnergyLabel = "Daily Energy (kWh)";
    public const string PcOffLegendLabel = "— = PC off";
    public const string PcOffDashSymbol = "—";
    public const string TodayShortLabel = "Today";
    public const string MonthlyCalendarLabel = "Monthly Calendar (kWh/day)";
    public const string MonthCalendarLegendOffLabel = "Off";
    public const string MonthCalendarLegendSeparator = "·";
    public const string MonthCalendarLegendOutageLabel = "Outage";

    public const string TotalKwhKpiLabel = "TOTAL kWh";
    public const string AvgPerDayKpiLabel = "AVG / DAY";
    public const string AvrFixesKpiLabel = "AVR FIXES";
    public const string OutagesKpiLabel = "OUTAGES";

    public const string NoOutagesRecordedLabel = "No outages recorded";
    public const string NoOutagesSubtitleLabel = "Grid stability 100% — events appear here automatically";
    public const string OutageGridRestoredLabel = "Grid restored";
    public const string OutageAutoShutdownRiskLabel = "Auto-shutdown avoided";

    public const string BatteryTestLabel = "Battery test";
    public const string BatteryTestRunningLabel = "Test in progress";
    public const string MuteAlarmLabel = "Mute alarm";
    public const string UnmuteAlarmLabel = "Unmute alarm";

    public const string TipAcRange = "Lowest and highest AC wall voltage recorded today.";
    public const string TipEvents = "AVR = Automatic Voltage Regulation fixes (grid sag/surge corrected without battery). Outages = real power cuts.";
    public const string TipPeukertRuntime = "Estimated runtime at current load using Peukert's non-linear lead-acid discharge curve.";
    public const string TipStage = "Float = 100% charged (gentle ~13.8V maintenance). Charging = recharging after outage. Discharging = running on battery.";
    public const string TipHealthRint = "Battery health & internal resistance (Rint) measured from voltage sag during self-test or outage.";
    public const string TipFree = "Remaining UPS capacity before reaching the 1200 W hardware ceiling.";
    public const string TipSessionMax = "Highest PC power draw recorded in this active session.";
    public const string TipToday = "Total energy consumed today so far (Watts integrated over time).";
    public const string TipDailyEnergy = "Each bar shows total electricity (kWh) consumed by your setup on that day. Dashed slot means PC was off.";
    public const string TipMonthlyCalendar = "30-day activity calendar. Blank dashed days mean the PC was off; dots mark power outages.";
    public const string TipTotalKwh = "Total energy consumed across the selected period (excluding off days).";
    public const string TipAvgPerDay = "Average daily kWh across days the PC was actually used.";
    public const string TipAvrFixes = "Automatic Voltage Regulation events (grid sag/surge fixed without battery).";
    public const string TipOutages = "Total power cuts where the UPS switched to battery.";

    public const string BenchmarkJsonPrefix = "VOLTTRAY_BENCHMARK_JSON:";

    public static IReadOnlyList<string> WeekdayHeaders { get; } = ["M", "T", "W", "T", "F", "S", "S"];
}
