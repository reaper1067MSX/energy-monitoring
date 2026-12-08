namespace VoltTray.UI.Tray;

internal enum TrayVisualState
{
    Online = 0,
    Charging = 1,
    AvrActive = 2,
    OnBattery = 3,
    CriticalLow = 4,
    UpsFault = 5,
    LostConnection = 6,
    Paused = 7
}
