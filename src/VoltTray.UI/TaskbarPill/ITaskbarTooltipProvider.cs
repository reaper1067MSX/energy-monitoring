using VoltTray.UI.Models;

namespace VoltTray.UI.TaskbarPill;

/// <summary>
/// Port for attaching, updating, and positioning a native hover tooltip for the taskbar pill.
/// </summary>
public interface ITaskbarTooltipProvider : IDisposable
{
    bool IsRegistered { get; }
    bool IsVisible { get; }

    void Attach(nint ownerWindowHandle);
    void Update(TooltipMessage message);
    void ShowAt(ViewRect anchorBounds);
    void Hide();
    void EnsureTopmost();
}
