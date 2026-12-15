using VoltTray.Core.Safety;
using VoltTray.Core.Updates;
using VoltTray.Shared;

namespace VoltTray.Core.Telemetry;

public sealed record UserSettings(
    UpsModelPreset SelectedModel = UpsModelPreset.ForzaNt2401Pro,
    TrayIconMode? IconMode = null,
    ThemePreference ThemePreference = ThemePreference.Auto,
    int PollingIntervalMs = ApplicationDefaults.DefaultPollingIntervalMs,
    bool AutoShutdownEnabled = true,
    int CriticalBatteryPercent = SafetyConstants.DefaultCriticalBatteryPercent,
    int PreShutdownWarningSeconds = SafetyConstants.DefaultPreShutdownWarningSeconds,
    bool StartWithWindows = false,
    bool AutoMuteOvernight = false,
    bool AnchorPillNextToClock = true,
    bool AutoCheckUpdates = true,
    UpdateChannel UpdateChannel = UpdateChannel.Stable)
{
    public UserSettings WithClampedRanges(
        int minPollingIntervalMs,
        int maxPollingIntervalMs,
        int minPreShutdownWarningSeconds)
    {
        return this with
        {
            PollingIntervalMs = Math.Clamp(PollingIntervalMs, minPollingIntervalMs, maxPollingIntervalMs),
            CriticalBatteryPercent = Math.Clamp(
                CriticalBatteryPercent,
                SafetyConstants.MinCriticalBatteryPercent,
                SafetyConstants.MaxCriticalBatteryPercent),
            PreShutdownWarningSeconds = Math.Clamp(
                PreShutdownWarningSeconds,
                minPreShutdownWarningSeconds,
                SafetyConstants.MaxPreShutdownWarningSeconds)
        };
    }
}
