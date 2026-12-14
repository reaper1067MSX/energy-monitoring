using VoltTray.UI.Models;

namespace VoltTray.UI.TaskbarPill;

/// <summary>
/// Screen-space geometry snapshot of Windows 11 taskbar system tray elements resolved via UI Automation.
/// </summary>
public sealed record TaskbarPillGeometrySnapshot(
    ViewRect? ClockButtonRect,
    ViewRect? ControlCenterRect,
    ViewRect? ClockSpacerRect,
    bool IsClockSpacerActive);
