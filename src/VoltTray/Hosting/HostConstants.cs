namespace VoltTray.Hosting;

public static class HostConstants
{
    public const int ConsecutiveErrorsBeforeCommLost = 3;
    public const int PollingStopTimeoutMs = 500;
    public const int MaxReconnectBackoffMs = 5000;
    public const int BackoffMultiplier = 2;
    public const int MinimumPauseTimerMs = 1;
    public const int FallbackAnchorSizePx = 32;
    public const int FallbackAnchorOffsetPx = 40;
    public const int UnknownBatteryPercentage = 0;
    public const string ToggleBeeperOperation = "HostLifecycle.ToggleBeeper";
    public const string TriggerSelfTestOperation = "HostLifecycle.TriggerSelfTest";
    public const string RetryUsbScanOperation = "HostLifecycle.RetryUsbScan";
    public const string ToastArgOpenPopover = "open-popover";
    public const string ToastArgMuteAlarm = "mute-alarm";
    public const string ToastArgOpenOutages = "open-outages";
    public const string ToastArgRetryUsb = "retry-usb";
    public const string ToastArgOpenSettings = "open-settings";
    public const string DefaultMutexName = @"Global\VoltTray_SingleInstance_Mutex";
    public const string GlobalMutexPrefix = @"Global\";
    public const int OvernightMuteStartHour = 23;
    public const int OvernightMuteEndHour = 7;
    public const int MinimumPollingIntervalMs = 500;
    public const int MaximumPollingIntervalMs = 30000;
    public const int UpdateStartupCheckDelayMs = 15_000;
    public const int UpdateCheckIntervalHours = 24;
}
