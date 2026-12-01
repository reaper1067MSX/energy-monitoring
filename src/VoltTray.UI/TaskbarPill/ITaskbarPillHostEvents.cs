using VoltTray.UI.Models;

namespace VoltTray.UI.TaskbarPill;

/// <summary>
/// Internal host lifecycle signals emitted by a native taskbar pill window so decorators can react without coupling.
/// </summary>
internal interface ITaskbarPillHostEvents
{
    nint WindowHandle { get; }

    event Action<nint>? OnNativeWindowRecreated;
    event Action<ViewRect>? OnHoverEntered;
    event Action? OnHoverExited;
    event Action? OnZOrderRestored;
}
