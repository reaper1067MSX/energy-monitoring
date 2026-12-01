namespace VoltTray.UI.Tokens;

public static class LocalizationConstants
{
    public const string SpanishCulturePrefix = "es";
    public const string UnavailablePlaceholder = "--";

    public const string RegistryPersonalizePath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    public const string AppsUseLightThemeValue = "AppsUseLightTheme";
    public const string SystemUsesLightThemeValue = "SystemUsesLightTheme";

    public const int VkTab = 0x09;
    public const int VkReturn = 0x0D;
    public const int VkEscape = 0x1B;
    public const int VkSpace = 0x20;

    public const string StatusOnlineEn = "Online";
    public const string StatusOnlineEs = "En línea";
    public const string StatusOnBatteryEn = "On battery";
    public const string StatusOnBatteryEs = "En batería";
    public const string StatusAvrEn = "AVR Active";
    public const string StatusAvrEs = "Regulación AVR";
    public const string StatusFaultEn = "UPS Fault";
    public const string StatusFaultEs = "Falla del UPS";
    public const string StatusNoCommEn = "No communication";
    public const string StatusNoCommEs = "Sin comunicación";
    public const string StatusPausedEn = "Paused";
    public const string StatusPausedEs = "Pausado";

    public const string GridSectionEn = "Grid & Inverter";
    public const string GridSectionEs = "Red e Inversor";
    public const string BatterySectionEn = "Battery";
    public const string BatterySectionEs = "Batería";
    public const string ActiveLoadSectionEn = "Active Load";
    public const string ActiveLoadSectionEs = "Carga Activa";

    public const string InputLabelEn = "Input";
    public const string InputLabelEs = "Entrada";
    public const string OutputLabelEn = "Output";
    public const string OutputLabelEs = "Salida";
    public const string TemperatureLabelEn = "Temp";
    public const string TemperatureLabelEs = "Temp";
    public const string RuntimeLabelEn = "Runtime";
    public const string RuntimeLabelEs = "Autonomía";
    public const string LoadCapacitySuffixEn = "load";
    public const string LoadCapacitySuffixEs = "carga";
    public const string LoadOfSeparatorEn = "of";
    public const string LoadOfSeparatorEs = "de";
    public const string LastFaultLabelEn = "Last fault";
    public const string LastFaultLabelEs = "Últ. falla";
    public const string ModeLabelEn = "Mode";
    public const string ModeLabelEs = "Modo";
    public const string ModeLineInteractiveEn = "Line-Int";
    public const string ModeLineInteractiveEs = "Line-Int";
    public const string ModeAvrEn = "AVR Boost";
    public const string ModeAvrEs = "AVR Boost";
    public const string ModeInverterEn = "Inverter";
    public const string ModeInverterEs = "Inversor";
    public const string InputAcMicroLabelEn = "INPUT AC";
    public const string InputAcMicroLabelEs = "ENTRADA AC";
    public const string RuntimeMicroLabelEn = "PEUKERT RUNTIME";
    public const string RuntimeMicroLabelEs = "AUTONOMÍA PEUKERT";
    public const string CapacityLabelEn = "Capacity";
    public const string CapacityLabelEs = "Capacidad";
    public const string Cell1Label = "Bat 1";
    public const string Cell2Label = "Bat 2";

    public const string BatteryTestEn = "Battery test";
    public const string BatteryTestEs = "Prueba de batería";
    public const string BatteryTestRunningEn = "Test in progress";
    public const string BatteryTestRunningEs = "Prueba en curso";
    public const string MuteAlarmEn = "Mute alarm";
    public const string MuteAlarmEs = "Silenciar alarma";
    public const string UnmuteAlarmEn = "Unmute alarm";
    public const string UnmuteAlarmEs = "Activar alarma";

    public const string ExitTitleEn = "Close VoltTray?";
    public const string ExitTitleEs = "¿Cerrar VoltTray?";
    public const string ExitBodyEn = "UPS monitoring will stop. Your PC will not shut down or hibernate automatically during a prolonged power outage.";
    public const string ExitBodyEs = "El monitoreo del UPS se detendrá. Tu PC no se apagará ni hibernará automáticamente si ocurre un corte de energía prolongado.";
    public const string ExitPauseLabelEn = "Pause monitoring";
    public const string ExitPauseLabelEs = "Pausar monitoreo";
    public const string ExitPauseHelpEn = "releases the USB port and keeps VoltTray in the tray.";
    public const string ExitPauseHelpEs = "libera el puerto USB y deja VoltTray en la bandeja.";
    public const string ExitCloseLabelEn = "Close completely";
    public const string ExitCloseLabelEs = "Cerrar por completo";
    public const string ExitCloseHelpEn = "exits VoltTray and frees its memory.";
    public const string ExitCloseHelpEs = "cierra VoltTray y libera la memoria.";
    public const string ExitCancelEn = "Cancel";
    public const string ExitCancelEs = "Cancelar";

    public const string MenuOpenEn = "Open";
    public const string MenuOpenEs = "Abrir panel";
    public const string MenuUsbMonitoringEn = "USB monitoring active";
    public const string MenuUsbMonitoringEs = "Monitoreo USB activo";
    public const string MenuBatteryTestEn = "Battery test (10s)";
    public const string MenuBatteryTestEs = "Prueba de batería (10s)";
    public const string MenuMuteAlarmEn = "Mute alarm";
    public const string MenuMuteAlarmEs = "Silenciar alarma";
    public const string MenuDarkModeEn = "Dark mode";
    public const string MenuDarkModeEs = "Modo oscuro";
    public const string MenuCompactIconEn = "Compact icon (Ring)";
    public const string MenuCompactIconEs = "Ícono compacto (Anillo)";
    public const string MenuExitEn = "Exit VoltTray...";
    public const string MenuExitEs = "Salir de VoltTray...";

    public const string AcRangeLabel = "AC Range";
    public const string EventsLabel = "Events";
    public const string StageLabel = "Stage";
    public const string StageFloatLabel = "Float";
    public const string StageChargingLabel = "Charging";
    public const string StageDischargingLabel = "Discharging";
    public const string FreeKpiLabel = "FREE";
    public const string SessionMaxKpiLabel = "SESSION MAX";
    public const string TodayKpiLabel = "TODAY";
    public const string HistorySectionTitle = "Energy & Grid History";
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
}
