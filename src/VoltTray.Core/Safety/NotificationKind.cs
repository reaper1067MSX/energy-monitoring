namespace VoltTray.Core.Safety;

public enum NotificationKind
{
    Generic = 0,
    PowerOutage = 1,
    AcRestored = 2,
    ConnectionLost = 3,
    WeakBattery = 4,
    CriticalLowBattery = 5,
    DryRunShutdown = 6
}
