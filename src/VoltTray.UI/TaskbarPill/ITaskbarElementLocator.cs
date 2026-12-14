namespace VoltTray.UI.TaskbarPill;

/// <summary>
/// Resolves Windows 11 taskbar system tray element bounds without blocking the UI thread.
/// </summary>
internal interface ITaskbarElementLocator : IDisposable
{
    /// <summary>
    /// Returns the most recently cached taskbar element geometry snapshot, or <see langword="null"/> if unavailable.
    /// </summary>
    TaskbarPillGeometrySnapshot? GetLatestSnapshot();

    /// <summary>
    /// Requests an asynchronous refresh of the cached taskbar element geometry snapshot.
    /// </summary>
    void RequestRefresh();
}
