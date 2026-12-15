namespace VoltTray.UI.TaskbarPill;

/// <summary>
/// Manages the native XAML Diagnostics spacer injected before the Windows 11 taskbar clock.
/// </summary>
internal interface IShellSpacerBridge : IDisposable
{
    /// <summary>
    /// Current runtime status of the bridge.
    /// </summary>
    ShellBridgeStatus Status { get; }

    /// <summary>
    /// Ensures the spacer is attached to Explorer with the requested physical pixel dimensions.
    /// </summary>
    void EnsureAttached(int requestedWidthPx, int requestedHeightPx);

    /// <summary>
    /// Updates the requested physical pixel dimensions of the spacer.
    /// </summary>
    void UpdateDimensions(int requestedWidthPx, int requestedHeightPx);

    /// <summary>
    /// Signals Explorer to remove the spacer cleanly.
    /// </summary>
    void Detach();
}
