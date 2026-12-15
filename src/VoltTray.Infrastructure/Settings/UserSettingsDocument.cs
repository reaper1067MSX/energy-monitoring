namespace VoltTray.Infrastructure.Settings;

internal sealed class UserSettingsDocument
{
    public string? SelectedModel { get; set; }
    public string? IconMode { get; set; }
    public string? ThemePreference { get; set; }
    public int? PollingIntervalMs { get; set; }
    public bool? AutoShutdownEnabled { get; set; }
    public int? CriticalBatteryPercent { get; set; }
    public int? PreShutdownWarningSeconds { get; set; }
    public bool? StartWithWindows { get; set; }
    public bool? AutoMuteOvernight { get; set; }
    public bool? AnchorPillNextToClock { get; set; }
    public bool? AutoCheckUpdates { get; set; }
    public string? UpdateChannel { get; set; }
}
