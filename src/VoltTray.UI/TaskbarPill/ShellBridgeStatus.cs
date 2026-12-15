namespace VoltTray.UI.TaskbarPill;

/// <summary>
/// Runtime status of the native taskbar clock spacer bridge.
/// </summary>
public enum ShellBridgeStatus
{
    Uninitialized = 0,
    Active = 1,
    FallbackUnavailable = 2,
    FallbackConflict = 3,
    Disconnecting = 4
}
