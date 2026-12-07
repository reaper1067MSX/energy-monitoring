namespace VoltTray.Core.Safety;

public static class SafetyConstants
{
    public const int DefaultRuntimeThresholdMinutes = 5;
    public const int ConfirmationReadingThreshold = 2;
    public const double SelfTestCooldownSeconds = 3.0;
    public const double CriticalBlockVoltageCutoffDc = 10.8;
    public const int DefaultCriticalBatteryPercent = 20;
    public const int MinCriticalBatteryPercent = 5;
    public const int MaxCriticalBatteryPercent = 40;
    public const int DefaultPreShutdownWarningSeconds = 0;
    public const int MaxPreShutdownWarningSeconds = 300;
    public const int DefaultPostponeMinutes = 5;
    public const int WarningTickIntervalMs = 1000;
}
