using VoltTray.Core.Safety;
using VoltTray.Core.Telemetry;

namespace VoltTray.UI.Tray;

internal static class TrayVisualStateResolver
{
    public static TrayVisualState Resolve(
        UpsOperationalState state,
        int batteryPct,
        bool isAvrActive = false,
        int criticalBatteryPercent = SafetyConstants.DefaultCriticalBatteryPercent)
    {
        if (state == UpsOperationalState.Paused)
        {
            return TrayVisualState.Paused;
        }

        if (state == UpsOperationalState.CommunicationsLost)
        {
            return TrayVisualState.LostConnection;
        }

        if (state == UpsOperationalState.Fault)
        {
            return TrayVisualState.UpsFault;
        }

        if (state == UpsOperationalState.BatteryLow
            || (state == UpsOperationalState.OnBattery && batteryPct <= criticalBatteryPercent))
        {
            return TrayVisualState.CriticalLow;
        }

        if (state == UpsOperationalState.OnBattery)
        {
            return TrayVisualState.OnBattery;
        }

        if (state == UpsOperationalState.ChargingAvr || isAvrActive)
        {
            return TrayVisualState.AvrActive;
        }

        if (state == UpsOperationalState.LineNormal && batteryPct < 100)
        {
            return TrayVisualState.Charging;
        }

        return TrayVisualState.Online;
    }
}
