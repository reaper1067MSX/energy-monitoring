namespace VoltTray.UI.Settings;

internal static class SettingsUiConstants
{
    public const string MsSettingsScheme = "ms-settings";
    public const string TaskbarSettingsUri = "ms-settings:taskbar";
    public const string InvalidUriErrorCode = "settings.invalid_uri";
    public const string ShellLaunchErrorCode = "settings.shell_launch_failed";
    public const double MinPollingSeconds = 0.5;
    public const double MaxPollingSeconds = 30.0;
    public const double PollingStepSeconds = 0.5;
    public const double MillisecondsPerSecond = 1000.0;
    public const int MinPollingIntervalMs = 500;
    public const int MaxPollingIntervalMs = 30000;
    public const int DefaultCriticalBatteryPercent = 20;
    public const int MinCriticalBatteryPercent = 5;
    public const int MaxCriticalBatteryPercent = 40;
    public const int DefaultPreShutdownWarningSeconds = 0;
    public const int MinPreShutdownWarningSeconds = 0;
    public const int MaxPreShutdownWarningSeconds = 300;
}
