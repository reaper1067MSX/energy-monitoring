namespace VoltTray.UI.Atoms;

public static class SvgIconConstants
{
    public const float ViewBoxSize = 24f;
    public const float StandardStrokeWidth = 1.8f;
    public const float CheckStrokeWidth = 3f;
    public const float TrayStrokeWidth = 1.6f;
    public const float PowerStrokeWidth = 2.2f;
    public const float OnBatteryTextStrokeWidth = 1.6f;
    public const float NoCommDashOn = 3f;
    public const float NoCommDashOff = 2f;
    public const float SettingsDashOn = 3f;
    public const float SettingsDashOff = 2.2f;
    public const double LuminanceMidpoint = 128.0;

    public const string DefaultWhiteHex = "#FFFFFF";
    public const string DefaultOnlineGreenHex = "#6CCB5F";
    public const string DefaultOnBatteryBgHex = "#FFB84D";
    public const string DefaultOnBatteryTextHex = "#1A1200";
    public const string DefaultAvrWaveHex = "#7CC4FF";
    public const string DefaultFaultRedHex = "#FF7B72";
    public const string DefaultFaultDetailHex = "#1A0505";
    public const string DefaultNoCommGrayHex = "#9AA0A6";
    public const string DefaultWarningDetailHex = "#1A1200";

    public const string StatusCheckPath = "M5 12.5l4.5 4.5L19 7.5";
    public const string TelemetryGridPath = "M12 2v6m-4-6v6m8 2H8a3 3 0 0 0-3 3v2a3 3 0 0 0 3 3h8a3 3 0 0 0 3-3v-2a3 3 0 0 0-3-3zM12 18v4";
    public const string TelemetryTemperaturePath = "M14 14.76V3.5a2.5 2.5 0 0 0-5 0v11.26a4.5 4.5 0 1 0 5 0z";
    public const string TelemetryBatteryBankPath = "M5 4v2m3-2v2m8-2v2m3-2v2m-9 8h2";
    public const string TelemetryLoadPath = "M8 20h8m-4-4v4";
    public const string TelemetryOutputPath = "M7 12h10M13 8l4 4-4 4";
    public const string TelemetryRuntimePath = "M12 9v4l2.5 2.5M10 2h4m-2 0v3";
    public const string TelemetryFrequencyPath = "M2 12c2.5-7 4.5-7 7 0s4.5 7 7 0 4.5-7 6 0";
    public const string TelemetryCellPath = "M21 10v4M7 10v4m4-4v4";
    public const string TelemetryShieldPath = "M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z M9 12l2 2 4-4";
    public const string MenuBatteryTestPath = "M2 12h5l2-6 4 12 2-6h7";
    public const string MenuExitPath = "M10 4H5v16h5M15 8l4 4-4 4M19 12H9";
    public const string MenuMuteAlarmWavePath = "M4 9h4l5-4v14l-5-4H4z";
    public const string MenuMuteAlarmCrossPath = "M17 9l5 6M22 9l-5 6";
    public const string MenuOpenPath = "M3 9h18";
    public const string MenuUsbPath = "M12 3v14M12 8l4 2v3M12 11l-4-2";
    public const string TelemetryBeeperWavePath = "M11 5L6 9H2v6h4l5 4V5z";
    public const string TelemetryBeeperArcsPath = "M15.54 8.46a5 5 0 0 1 0 7.07m2.83-9.9a9 9 0 0 1 0 12.73";
    public const string TelemetryBeeperMutePath = "M11 5L6 9H2v6h4l5 4V5zM22 9l-6 6m0-6l6 6";
    public const string ActionPowerPath = "M12 3v8M6.5 6.5a8 8 0 1 0 11 0";
    public const string DialogWarningPath = "M12 2.5L22.5 20.5H1.5Z";
    public const string TrayAvrWavePath = "M4.5 12c1.5-3 3-3 4.2 0s2.7 3 4.2 0 2.2-2 3.3-1.2";
    public const string TrayNoCommSlashPath = "M4 20L20 4";
    public const string TrayOnBatterySevenPath = "M6.2 8.2H11.0L8.0 16.0";
    public const string TrayOnBatteryThreePath = "M13.0 8.8C13.8 8.0 16.8 8.0 17.2 9.8C17.5 11.0 16.0 11.8 14.6 11.9C16.4 12.0 17.7 13.0 17.4 14.5C17.0 16.2 13.8 16.4 12.9 15.2";

    public const string TrayOnline = "tray-online.svg";
    public const string TrayOnBattery = "tray-on-battery.svg";
    public const string TrayAvr = "tray-avr.svg";
    public const string TrayFault = "tray-fault.svg";
    public const string TrayNoComm = "tray-no-comm.svg";
    public const string StatusCheck = "status-check.svg";
    public const string TelemetryGrid = "telemetry-grid.svg";
    public const string TelemetryBatteryBank = "telemetry-battery-bank.svg";
    public const string TelemetryLoad = "telemetry-load.svg";
    public const string TelemetryOutput = "telemetry-output.svg";
    public const string TelemetryRuntime = "telemetry-runtime.svg";
    public const string TelemetryFrequency = "telemetry-frequency.svg";
    public const string TelemetryCell = "telemetry-cell.svg";
    public const string TelemetryBeeper = "telemetry-beeper.svg";
    public const string TelemetryBeeperMute = "telemetry-beeper-mute.svg";
    public const string TelemetryShield = "telemetry-shield.svg";
    public const string TelemetryTemperature = "telemetry-temperature.svg";
    public const string MenuBatteryTest = "menu-battery-test.svg";
    public const string MenuExit = "menu-exit.svg";
    public const string MenuMuteAlarm = "menu-mute-alarm.svg";
    public const string MenuOpen = "menu-open.svg";
    public const string MenuSettings = "menu-settings.svg";
    public const string MenuUsb = "menu-usb.svg";
    public const string ActionPause = "action-pause.svg";
    public const string ActionPower = "action-power.svg";
    public const string DialogWarning = "dialog-warning.svg";

    public static readonly string[] AllIconNames =
    [
        ActionPause,
        ActionPower,
        DialogWarning,
        MenuBatteryTest,
        MenuExit,
        MenuMuteAlarm,
        MenuOpen,
        MenuSettings,
        MenuUsb,
        StatusCheck,
        TelemetryBatteryBank,
        TelemetryBeeper,
        TelemetryBeeperMute,
        TelemetryCell,
        TelemetryFrequency,
        TelemetryGrid,
        TelemetryLoad,
        TelemetryOutput,
        TelemetryRuntime,
        TelemetryShield,
        TelemetryTemperature,
        TrayAvr,
        TrayFault,
        TrayNoComm,
        TrayOnBattery,
        TrayOnline
    ];
}
